// Stage 7a: Angular workspace discovery.
//
// Everything is read with the TypeScript compiler API, never with regex:
// - angular.json / package.json with TypeScript's JSON-with-comments parser (ts.parseConfigFileTextToJson),
// - each project's tsconfig with ts.readConfigFile + ts.parseJsonConfigFileContent (extends, include/exclude, paths),
// - source files from ts.createProgram: the files actually reached through imports, not just the tsconfig roots.
// Paths in the output are relative to the workspace root with '/' separators, so results are machine-independent.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import ts from 'typescript';

/**
 * @param {string} workspaceDir
 * @param {object[]} [diagnostics] list to append to (shared with later steps of the same analysis)
 * @returns {{ result: object, diagnostics: object[], programs: Map<string, import('typescript').Program>, root: string }}
 *   programs: one TypeScript program per project that has sources (by project name), for later steps.
 */
export function discover(workspaceDir, diagnostics = []) {
  const root = path.resolve(workspaceDir);
  const programs = new Map();
  const rel = (p) => path.relative(root, p).split(path.sep).join('/');
  // Messages (TypeScript's included) must not carry machine-specific absolute paths.
  const diag = (severity, code, message, project = null, location = null) =>
    diagnostics.push({ severity, code, message: message.split(root + path.sep).join(''), project, location });

  const result = {
    workspaceRoot: root,
    framework: 'Angular',
    workspaceVersion: null,
    newProjectRoot: null,
    versions: {
      angularDeclared: null,
      angularInstalled: null,
      typeScriptDeclared: null,
      typeScriptInstalled: null,
      dependenciesInstalled: false,
    },
    projects: [],
  };

  const done = () => ({ result, diagnostics, programs, root });
  if (!fs.existsSync(root) || !fs.statSync(root).isDirectory()) {
    diag('Error', 'FE100', `Workspace directory '${workspaceDir}' does not exist.`);
    return done();
  }

  const angularJsonPath = path.join(root, 'angular.json');
  if (!fs.existsSync(angularJsonPath)) {
    diag('Error', 'FE101', 'No angular.json in the workspace directory: not an Angular CLI workspace (Nx workspace.json and pre-v6 .angular-cli.json are not supported).');
    return done();
  }
  const angular = readJsonc(angularJsonPath, rel, diag);
  if (!angular) return done();

  result.workspaceVersion = typeof angular.version === 'number' ? angular.version : null;
  result.newProjectRoot = typeof angular.newProjectRoot === 'string' ? angular.newProjectRoot : null;

  readVersions(root, rel, diag, result.versions);

  const projects = angular.projects && typeof angular.projects === 'object' ? angular.projects : {};
  if (Object.keys(projects).length === 0)
    diag('Warning', 'FE113', 'angular.json defines no projects.');

  for (const name of Object.keys(projects).sort(ordinal))
    result.projects.push(readProject(root, name, projects[name] ?? {}, rel, diag, programs));

  return done();
}

function readProject(root, name, p, rel, diag, programs) {
  const targets = p.architect ?? p.targets ?? {};
  const build = targets.build;
  const project = {
    name,
    projectType: typeof p.projectType === 'string' ? p.projectType : null,
    root: typeof p.root === 'string' ? p.root : '',
    sourceRoot: typeof p.sourceRoot === 'string' ? p.sourceRoot : null,
    prefix: typeof p.prefix === 'string' ? p.prefix : null,
    builder: null,
    tsConfig: null,
    entry: null,
    fileReplacements: [],
    configurations: [],
    defaultConfiguration: null,
    sourceFiles: [],
  };

  if (project.projectType === null)
    diag('Warning', 'FE108', `Project '${name}' has no projectType (expected "application" or "library").`, name);

  if (!build) {
    diag('Info', 'FE109', `Project '${name}' has no build target; its sources are not analyzed.`, name);
    return project;
  }

  project.builder = typeof build.builder === 'string' ? build.builder : null;
  const options = build.options ?? {};
  project.entry = firstString(options.browser, options.main, options.project);
  project.defaultConfiguration = typeof build.defaultConfiguration === 'string' ? build.defaultConfiguration : null;
  project.fileReplacements = replacements(root, name, '(options)', options.fileReplacements, diag);

  const configurations = build.configurations ?? {};
  for (const configName of Object.keys(configurations).sort(ordinal)) {
    project.configurations.push({
      name: configName,
      fileReplacements: replacements(root, name, configName, configurations[configName]?.fileReplacements, diag),
    });
  }
  if (project.defaultConfiguration !== null && !(project.defaultConfiguration in configurations))
    diag('Warning', 'FE114', `Project '${name}': defaultConfiguration '${project.defaultConfiguration}' is not one of its build configurations.`, name);

  // Libraries built with ng-packagr name their tsconfig the same way.
  const tsConfig = typeof options.tsConfig === 'string' ? options.tsConfig : null;
  if (tsConfig === null) {
    diag('Warning', 'FE106', `Project '${name}': the build target has no tsConfig; its sources are not analyzed.`, name);
    return project;
  }
  project.tsConfig = tsConfig;
  const tsConfigPath = path.resolve(root, tsConfig);
  if (!fs.existsSync(tsConfigPath)) {
    diag('Error', 'FE106', `Project '${name}': tsConfig '${tsConfig}' not found; its sources are not analyzed.`, name);
    return project;
  }

  const compiled = sourceFiles(root, name, tsConfigPath, rel, diag);
  project.sourceFiles = compiled.files;
  if (compiled.program) programs.set(name, compiled.program);
  return project;
}

function replacements(root, project, configuration, list, diag) {
  if (!Array.isArray(list)) return [];
  const result = [];
  for (const r of list) {
    const replace = firstString(r?.replace, r?.src);
    const withFile = firstString(r?.with, r?.replaceWith);
    if (replace === null || withFile === null) {
      diag('Warning', 'FE105', `Project '${project}', configuration '${configuration}': a fileReplacements entry has no replace/with path.`, project);
      continue;
    }
    for (const file of [replace, withFile]) {
      if (!fs.existsSync(path.resolve(root, file)))
        diag('Warning', 'FE105', `Project '${project}', configuration '${configuration}': file replacement path '${file}' does not exist.`, project);
    }
    result.push({ replace, with: withFile });
  }
  return result;
}

function sourceFiles(root, project, tsConfigPath, rel, diag) {
  const read = ts.readConfigFile(tsConfigPath, ts.sys.readFile);
  if (read.error) {
    report(diag, 'FE110', project, read.error, rel);
    return { files: [], program: null };
  }
  const parsed = ts.parseJsonConfigFileContent(read.config, ts.sys, path.dirname(tsConfigPath), undefined, tsConfigPath);
  for (const error of parsed.errors) report(diag, 'FE111', project, error, rel);

  const program = ts.createProgram({ rootNames: parsed.fileNames, options: parsed.options, projectReferences: parsed.projectReferences });
  for (const error of program.getOptionsDiagnostics()) report(diag, 'FE111', project, error, rel);
  for (const error of program.getSyntacticDiagnostics()) report(diag, 'FE112', project, error, rel);

  // Project sources: files reached through imports, inside the workspace, excluding packages and declaration files.
  const files = program.getSourceFiles()
    .filter((sf) => !sf.isDeclarationFile && !program.isSourceFileFromExternalLibrary(sf))
    .map((sf) => path.resolve(sf.fileName))
    .filter((file) => !rel(file).startsWith('..') && !file.split(path.sep).includes('node_modules'))
    .map(rel)
    .sort(ordinal);
  return { files, program };
}

function readVersions(root, rel, diag, versions) {
  const packageJsonPath = path.join(root, 'package.json');
  if (!fs.existsSync(packageJsonPath)) {
    diag('Warning', 'FE107', 'No package.json in the workspace: declared Angular and TypeScript versions are unknown.');
  } else {
    const pkg = readJsonc(packageJsonPath, rel, diag) ?? {};
    const declared = (name) => firstString(pkg.dependencies?.[name], pkg.devDependencies?.[name]);
    versions.angularDeclared = declared('@angular/core');
    versions.typeScriptDeclared = declared('typescript');
  }

  // Installed versions, resolved the way Node does (handles hoisting and parent node_modules).
  const require = createRequire(path.join(root, 'package.json'));
  const installed = (name) => {
    try {
      return JSON.parse(fs.readFileSync(require.resolve(`${name}/package.json`), 'utf8')).version ?? null;
    } catch {
      return null;
    }
  };
  versions.angularInstalled = installed('@angular/core');
  versions.typeScriptInstalled = installed('typescript');
  versions.dependenciesInstalled = versions.angularInstalled !== null;

  if (!versions.dependenciesInstalled)
    diag('Warning', 'FE103', "@angular/core is not installed (no node_modules): run 'npm install' in the workspace. Without it, Angular types cannot be resolved and later analysis is limited.");

  if (versions.typeScriptInstalled !== null && majorMinor(versions.typeScriptInstalled) !== majorMinor(ts.version))
    diag('Info', 'FE104', `The workspace uses TypeScript ${versions.typeScriptInstalled}; AppGraph analyzes with TypeScript ${ts.version}. Syntax newer than ${majorMinor(ts.version)} may not be understood.`);
}

function readJsonc(file, rel, diag) {
  const text = fs.readFileSync(file, 'utf8');
  const parsed = ts.parseConfigFileTextToJson(file, text);
  if (parsed.error) {
    report(diag, 'FE102', null, parsed.error, rel);
    return null;
  }
  return parsed.config;
}

export function report(diag, code, project, d, rel) {
  const severity = d.category === ts.DiagnosticCategory.Error ? 'Error' : d.category === ts.DiagnosticCategory.Warning ? 'Warning' : 'Info';
  let location = null;
  if (d.file && d.start !== undefined) {
    const start = d.file.getLineAndCharacterOfPosition(d.start).line + 1;
    const end = d.file.getLineAndCharacterOfPosition(d.start + (d.length ?? 0)).line + 1;
    location = { path: rel(path.resolve(d.file.fileName)), startLine: start, endLine: end };
  }
  diag(severity, code, `TS${d.code}: ${ts.flattenDiagnosticMessageText(d.messageText, ' ')}`, project, location);
}

export const ordinal = (a, b) => (a < b ? -1 : a > b ? 1 : 0);
const firstString = (...values) => values.find((v) => typeof v === 'string') ?? null;
const majorMinor = (version) => version.split('.').slice(0, 2).join('.');
