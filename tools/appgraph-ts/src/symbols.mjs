// Stage 7b: symbols of an Angular workspace (classes, interfaces, enums, type aliases, functions, exported variables),
// with Angular metadata for @Component / @Directive / @Pipe / @Injectable / @NgModule classes.
//
// Angular decorators are recognized by what they RESOLVE to (the type checker follows imports and aliases to the
// declaration in @angular/core), never by their name. When @angular/core is not installed, the import declaration
// itself (an AST node, not text) says where the name comes from; such results are marked confidence "Medium".
import fs from 'node:fs';
import path from 'node:path';
import ts from 'typescript';
import { ordinal } from './discover.mjs';

const ANGULAR_CORE = '@angular/core';
const CLASS_DECORATORS = ['Component', 'Directive', 'Pipe', 'Injectable', 'NgModule'];
const MEMBER_DECORATORS = ['Input', 'Output', 'HostListener', 'HostBinding', 'ViewChild', 'ViewChildren', 'ContentChild', 'ContentChildren'];
const SIGNAL_APIS = ['input', 'model', 'output', 'viewChild', 'viewChildren', 'contentChild', 'contentChildren'];
const LIFECYCLE_HOOKS = new Set(['ngOnChanges', 'ngOnInit', 'ngDoCheck', 'ngAfterContentInit', 'ngAfterContentChecked',
  'ngAfterViewInit', 'ngAfterViewChecked', 'ngOnDestroy']);

/**
 * @param {string} root workspace root
 * @param {object} discovery result of discover() (projects, versions)
 * @param {Map<string, ts.Program>} programs one program per project
 * @param {object[]} diagnostics shared list
 * @returns {{ files: object[], symbols: object[], nodeIds: Map<ts.Node, string>, contexts: Map<string, object> }}
 *   nodeIds: declaration node -> symbol/member ID (for relationships); contexts: file -> analysis context (checker, ...).
 */
export function extractSymbols(root, discovery, programs, diagnostics) {
  const rel = (p) => path.relative(root, path.resolve(p)).split(path.sep).join('/');
  const diag = (severity, code, message, project = null, location = null) =>
    diagnostics.push({ severity, code, message: message.split(root + path.sep).join(''), project, location });

  // Each file once, with every project that compiles it; analyzed with the first project's program (ordinal order).
  const fileProjects = new Map();
  for (const project of [...discovery.projects].sort((a, b) => ordinal(a.name, b.name))) {
    for (const file of project.sourceFiles) {
      if (!fileProjects.has(file)) fileProjects.set(file, []);
      fileProjects.get(file).push(project.name);
    }
  }
  const files = [...fileProjects.keys()].sort(ordinal).map((file) => ({ path: file, projects: fileProjects.get(file) }));

  const angularMajor = majorOf(discovery.versions.angularInstalled ?? discovery.versions.angularDeclared);
  const state = { syntacticOnly: 0, standaloneUnknown: 0 };
  const symbols = [];
  const nodeIds = new Map();
  const contexts = new Map();

  for (const { path: file, projects } of files) {
    const program = programs.get(projects[0]);
    const sourceFile = program?.getSourceFile(path.join(root, file));
    if (!sourceFile) continue;
    const context = { checker: program.getTypeChecker(), program, root, rel, diag, project: projects[0], angularMajor, state, nodeIds, sourceFile, file };
    contexts.set(file, context);
    symbols.push(...fileSymbols(sourceFile, context));
  }

  if (state.syntacticOnly > 0)
    diag('Info', 'FE125', `${state.syntacticOnly} Angular decorator(s) recognized from their import declarations only (@angular/core is not installed, so no type information); their confidence is Medium.`);
  if (state.standaloneUnknown > 0)
    diag('Info', 'FE122', `${state.standaloneUnknown} component(s)/directive(s)/pipe(s) do not set "standalone" and the Angular version is unknown, so whether they are standalone is unknown (the default became true in Angular 19).`);

  return { files, symbols, nodeIds, contexts };
}

// ====================================================================== per file

function fileSymbols(sourceFile, cx) {
  const file = cx.rel(sourceFile.fileName);
  const moduleSymbol = cx.checker.getSymbolAtLocation(sourceFile);
  const exported = new Set(moduleSymbol ? cx.checker.getExportsOfModule(moduleSymbol).map((s) => s.escapedName) : []);
  const result = [];

  for (const statement of sourceFile.statements) {
    const isDefault = hasModifier(statement, ts.SyntaxKind.DefaultKeyword);
    const isExported = (name) => hasModifier(statement, ts.SyntaxKind.ExportKeyword) || exported.has(name);

    if (ts.isClassDeclaration(statement)) {
      const name = statement.name?.text ?? 'default';
      result.push(classSymbol(statement, name, file, isExported(name) || isDefault, isDefault, cx));
    } else if (ts.isInterfaceDeclaration(statement)) {
      const name = statement.name.text;
      result.push(base(statement, name, 'Interface', file, isExported(name), false, cx, {
        extends: heritage(statement, ts.SyntaxKind.ExtendsKeyword, cx),
        members: statement.members.filter((m) => ts.isPropertySignature(m) || ts.isMethodSignature(m))
          .map((m) => plainMember(`${file}#${name}`, memberName(m.name), ts.isMethodSignature(m) ? 'Method' : 'Property', m, cx)),
      }));
    } else if (ts.isEnumDeclaration(statement)) {
      const name = statement.name.text;
      result.push(base(statement, name, 'Enum', file, isExported(name), false, cx, {
        members: statement.members.map((m) => plainMember(`${file}#${name}`, memberName(m.name), 'EnumMember', m, cx)),
      }));
    } else if (ts.isTypeAliasDeclaration(statement)) {
      const name = statement.name.text;
      result.push(base(statement, name, 'TypeAlias', file, isExported(name), false, cx));
    } else if (ts.isFunctionDeclaration(statement) && statement.body) {
      const name = statement.name?.text ?? 'default';
      result.push(base(statement, name, 'Function', file, isExported(name) || isDefault, isDefault, cx));
    } else if (ts.isVariableStatement(statement)) {
      for (const declaration of statement.declarationList.declarations) {
        if (!ts.isIdentifier(declaration.name)) continue;
        const name = declaration.name.text;
        if (isExported(name))
          result.push(base(declaration, name, 'Variable', file, true, false, cx));
      }
    }
  }

  // Angular classes nested inside functions or blocks are not analyzed: say so.
  const visitNested = (node, depth) => {
    if ((ts.isClassDeclaration(node) || ts.isClassExpression(node)) && depth > 0) {
      const decorator = angularClassDecorator(node, cx, false);
      if (decorator)
        cx.diag('Info', 'FE124', `An Angular @${decorator.kind} class that is not declared at the top level of the file is not analyzed.`, cx.project, location(node, cx));
    }
    ts.forEachChild(node, (child) => visitNested(child, depth + (ts.isSourceFile(node) ? 0 : 1)));
  };
  for (const statement of sourceFile.statements)
    ts.forEachChild(statement, (child) => visitNested(child, 1));

  return result;
}

/** Interface and enum members: same shape as class members, with only name, kind, type and line meaningful. */
function plainMember(symbolId, name, kind, node, cx) {
  cx.nodeIds.set(node, `${symbolId}.${name}`);
  return {
    id: `${symbolId}.${name}`, name, kind, access: null, static: false, async: false, readonly: false,
    type: node.type ? node.type.getText() : null, decorators: [], signal: null, lifecycleHook: false, parameters: [], line: line(node),
  };
}

function base(node, name, kind, file, exported, isDefault, cx, extra = {}) {
  cx.nodeIds.set(node, `${file}#${name}`);
  return {
    id: `${file}#${name}`,
    name,
    kind,
    file,
    exported,
    isDefault,
    location: location(node, cx),
    angular: null,
    extends: [],
    implements: [],
    members: [],
    ...extra,
  };
}

// ====================================================================== classes

function classSymbol(node, name, file, exported, isDefault, cx) {
  const symbol = base(node, name, 'Class', file, exported, isDefault, cx, {
    extends: heritage(node, ts.SyntaxKind.ExtendsKeyword, cx),
    implements: heritage(node, ts.SyntaxKind.ImplementsKeyword, cx),
  });
  const decorator = angularClassDecorator(node, cx);
  if (decorator)
    symbol.angular = angularMetadata(decorator, node, file, cx);
  symbol.members = classMembers(node, symbol.id, symbol.angular !== null, cx);
  return symbol;
}

function classMembers(node, symbolId, isAngular, cx) {
  const members = [];
  const ids = new Set();
  const declared = node.members.filter((m) =>
    ts.isConstructorDeclaration(m) || ts.isMethodDeclaration(m) || ts.isPropertyDeclaration(m) || ts.isGetAccessorDeclaration(m) || ts.isSetAccessorDeclaration(m));

  for (const m of declared) {
    // Overloads: keep the implementation (the declaration with a body), or the first signature when there is none.
    if ((ts.isMethodDeclaration(m) || ts.isConstructorDeclaration(m)) && !m.body) {
      const same = declared.filter((o) => o.kind === m.kind && (ts.isConstructorDeclaration(m) || memberName(o.name) === memberName(m.name)));
      if (same.some((o) => o.body) || same[0] !== m) continue;
    }
    const kind = ts.isConstructorDeclaration(m) ? 'Constructor' : ts.isMethodDeclaration(m) ? 'Method'
      : ts.isPropertyDeclaration(m) ? 'Property' : ts.isGetAccessorDeclaration(m) ? 'Getter' : 'Setter';
    const name = kind === 'Constructor' ? 'constructor' : memberName(m.name);
    let id = `${symbolId}.${name}`;
    if (ids.has(id)) id = `${id}:${kind === 'Setter' ? 'set' : kind.toLowerCase()}`;
    ids.add(id);
    cx.nodeIds.set(m, id);

    const decorators = (ts.getDecorators(m) ?? [])
      .map((d) => angularExport(calleeOf(d.expression), cx))
      .filter((r) => r && MEMBER_DECORATORS.includes(r.name))
      .map((r) => r.name);

    members.push({
      id,
      name,
      kind,
      access: m.name && ts.isPrivateIdentifier(m.name) ? 'private' : accessOf(m),
      static: hasModifier(m, ts.SyntaxKind.StaticKeyword),
      async: hasModifier(m, ts.SyntaxKind.AsyncKeyword),
      readonly: hasModifier(m, ts.SyntaxKind.ReadonlyKeyword),
      type: m.type ? m.type.getText() : null,
      decorators,
      signal: ts.isPropertyDeclaration(m) ? signalApi(m.initializer, cx) : null,
      lifecycleHook: isAngular && kind === 'Method' && LIFECYCLE_HOOKS.has(name),
      parameters: 'parameters' in m && m.parameters ? m.parameters.map((p) => ({
        name: p.name.getText(),
        type: p.type ? p.type.getText() : null,
        optional: !!p.questionToken || !!p.initializer,
        // Constructor parameter properties (private readonly http: HttpClient) are also class members.
        property: ts.isConstructorDeclaration(m) ? parameterProperty(p) : null,
      })) : [],
      line: line(m),
    });
  }
  return members;
}

/** e.g. `input.required<Product>()` → "input.required"; `model(1)` → "model"; only Angular's own functions count. */
function signalApi(initializer, cx) {
  if (!initializer || !ts.isCallExpression(initializer)) return null;
  const callee = initializer.expression;
  if (ts.isPropertyAccessExpression(callee) && callee.name.text === 'required') {
    const r = angularExport(callee.expression, cx);
    return r && SIGNAL_APIS.includes(r.name) ? `${r.name}.required` : null;
  }
  const r = angularExport(callee, cx);
  return r && SIGNAL_APIS.includes(r.name) ? r.name : null;
}

function parameterProperty(p) {
  const words = (p.modifiers ?? []).filter((m) => [ts.SyntaxKind.PublicKeyword, ts.SyntaxKind.PrivateKeyword, ts.SyntaxKind.ProtectedKeyword, ts.SyntaxKind.ReadonlyKeyword].includes(m.kind))
    .map((m) => m.getText());
  return words.length > 0 ? words.join(' ') : null;
}

// ====================================================================== Angular metadata

/** @param {boolean} [count] count syntactic-only recognitions for FE125 (not for classes that are then skipped) */
function angularClassDecorator(node, cx, count = true) {
  for (const d of ts.getDecorators(node) ?? []) {
    const r = angularExport(calleeOf(d.expression), cx);
    if (r && CLASS_DECORATORS.includes(r.name)) {
      if (!r.typed && count) cx.state.syntacticOnly++;
      return { kind: r.name, decorator: d, confidence: r.typed ? 'High' : 'Medium' };
    }
  }
  return null;
}

function angularMetadata({ kind, decorator, confidence }, node, file, cx) {
  const metadata = {
    kind,
    confidence,
    selector: null,
    exportAs: null,
    standalone: null,
    standaloneSource: null,
    template: null,
    styleUrls: [],
    imports: [],
    providers: [],
    declarations: [],
    exports: [],
    bootstrap: [],
    pipeName: null,
    pure: null,
    providedIn: null,
  };

  const call = ts.isCallExpression(decorator.expression) ? decorator.expression : null;
  const argument = call?.arguments[0];
  if (argument && !ts.isObjectLiteralExpression(argument)) {
    cx.diag('Warning', 'FE120', `@${kind} on '${node.name?.text ?? 'default'}' takes a non-literal argument; its metadata is not analyzed.`, cx.project, location(argument, cx));
    return metadata;
  }
  const props = new Map();
  for (const p of argument?.properties ?? []) {
    if (ts.isPropertyAssignment(p) && (ts.isIdentifier(p.name) || ts.isStringLiteral(p.name))) props.set(p.name.text, p.initializer);
    else if (p.name) cx.diag('Info', 'FE123', `@${kind} metadata '${p.name.getText()}' is not a plain property assignment; it is not analyzed.`, cx.project, location(p, cx));
  }
  const text = (name) => literalString(props.get(name), name, kind, cx);
  const refs = (name) => (props.has(name) ? references(props.get(name), name, kind, cx) : []);

  if (kind === 'Component' || kind === 'Directive' || kind === 'Pipe') {
    const explicit = props.get('standalone');
    if (explicit && (explicit.kind === ts.SyntaxKind.TrueKeyword || explicit.kind === ts.SyntaxKind.FalseKeyword)) {
      metadata.standalone = explicit.kind === ts.SyntaxKind.TrueKeyword;
      metadata.standaloneSource = 'Explicit';
    } else if (explicit) {
      cx.diag('Info', 'FE123', `@${kind} 'standalone' is not a boolean literal; it is not analyzed.`, cx.project, location(explicit, cx));
    } else if (cx.angularMajor !== null) {
      metadata.standalone = cx.angularMajor >= 19;
      metadata.standaloneSource = 'Default';
    } else {
      cx.state.standaloneUnknown++;
    }
  }

  if (kind === 'Component' || kind === 'Directive') {
    metadata.selector = text('selector');
    metadata.exportAs = text('exportAs');
    metadata.providers = refs('providers');
  }
  if (kind === 'Component') {
    metadata.imports = refs('imports');
    metadata.template = template(props, node, file, cx);
    const urls = [];
    if (props.has('styleUrl')) urls.push(text('styleUrl'));
    if (props.has('styleUrls')) {
      const list = props.get('styleUrls');
      if (ts.isArrayLiteralExpression(list)) list.elements.forEach((e) => urls.push(literalString(e, 'styleUrls', kind, cx)));
      else cx.diag('Info', 'FE123', '@Component \'styleUrls\' is not an array literal; it is not analyzed.', cx.project, location(list, cx));
    }
    metadata.styleUrls = urls.filter((u) => u !== null).map((u) => resolveAsset(u, 'styleUrl', node, file, cx));
  }
  if (kind === 'Pipe') {
    metadata.pipeName = text('name');
    const pure = props.get('pure');
    metadata.pure = pure ? pure.kind === ts.SyntaxKind.TrueKeyword ? true : pure.kind === ts.SyntaxKind.FalseKeyword ? false : null : true; // Angular default: pure
  }
  if (kind === 'Injectable') {
    const providedIn = props.get('providedIn');
    if (providedIn && (ts.isStringLiteral(providedIn) || ts.isNoSubstitutionTemplateLiteral(providedIn))) metadata.providedIn = providedIn.text;
    else if (providedIn && providedIn.kind === ts.SyntaxKind.NullKeyword) metadata.providedIn = null;
    else if (providedIn) metadata.providedIn = reference(providedIn, cx).name;
  }
  if (kind === 'NgModule') {
    metadata.declarations = refs('declarations');
    metadata.imports = refs('imports');
    metadata.exports = refs('exports');
    metadata.providers = refs('providers');
    metadata.bootstrap = refs('bootstrap');
  }
  return metadata;
}

function template(props, node, file, cx) {
  const url = props.get('templateUrl');
  const inline = props.get('template');
  const name = node.name?.text ?? 'default';
  if (url && inline)
    cx.diag('Warning', 'FE126', `@Component '${name}' sets both template and templateUrl (Angular rejects this); templateUrl is recorded.`, cx.project, location(inline, cx));
  if (!url && !inline) {
    cx.diag('Warning', 'FE126', `@Component '${name}' has neither template nor templateUrl.`, cx.project, location(node, cx));
    return null;
  }
  if (url) {
    const value = literalString(url, 'templateUrl', 'Component', cx);
    if (value === null) return null;
    const asset = resolveAsset(value, 'templateUrl', node, file, cx);
    return { inline: false, path: asset, startLine: null, endLine: null };
  }
  if (!(ts.isStringLiteral(inline) || ts.isNoSubstitutionTemplateLiteral(inline)))
    cx.diag('Info', 'FE123', `@Component '${name}' template is not a string literal; it is not analyzed.`, cx.project, location(inline, cx));
  const loc = location(inline, cx);
  return { inline: true, path: file, startLine: loc.startLine, endLine: loc.endLine };
}

/** A templateUrl/styleUrl relative to the component file, as a workspace-relative path; missing files are reported. */
function resolveAsset(url, what, node, file, cx) {
  const absolute = path.resolve(cx.root, path.dirname(file), url);
  const relative = cx.rel(absolute);
  if (!fs.existsSync(absolute))
    cx.diag('Warning', 'FE121', `${what} '${url}' of '${node.name?.text ?? 'default'}' does not exist (${relative}).`, cx.project, location(node, cx));
  return relative;
}

function literalString(expression, name, kind, cx) {
  if (!expression) return null;
  if (ts.isStringLiteral(expression) || ts.isNoSubstitutionTemplateLiteral(expression)) return expression.text;
  cx.diag('Info', 'FE123', `@${kind} '${name}' is not a string literal; it is not analyzed.`, cx.project, location(expression, cx));
  return null;
}

/** Entries of imports/providers/declarations/exports/bootstrap arrays, resolved to solution symbols or external packages. */
function references(expression, name, kind, cx, seen = new Set()) {
  if (!ts.isArrayLiteralExpression(expression)) {
    const spread = resolveArrayVariable(expression, cx, seen);
    if (spread) return references(spread, name, kind, cx, seen);
    cx.diag('Info', 'FE123', `@${kind} '${name}' is not an array literal; it is not analyzed.`, cx.project, location(expression, cx));
    return [];
  }
  const result = [];
  for (const element of expression.elements) {
    if (ts.isSpreadElement(element)) {
      const spread = resolveArrayVariable(element.expression, cx, seen);
      if (spread) result.push(...references(spread, name, kind, cx, seen));
      else cx.diag('Info', 'FE123', `@${kind} '${name}' spreads '${element.expression.getText()}', which is not a statically known array.`, cx.project, location(element, cx));
    } else if (ts.isArrayLiteralExpression(element)) {
      result.push(...references(element, name, kind, cx, seen));
    } else if (ts.isObjectLiteralExpression(element)) {
      result.push(providerObject(element, cx)); // { provide: X, useClass: Y }
    } else {
      result.push(reference(element, cx));
    }
  }
  return result;
}

/** `const SHARED = [A, B]` used as `imports: SHARED` or `[...SHARED]`: the array literal, when it is in the workspace. */
function resolveArrayVariable(expression, cx, seen) {
  if (!ts.isIdentifier(expression)) return null;
  const r = resolve(expression, cx);
  const declaration = r?.declaration;
  if (!declaration || seen.has(declaration) || !ts.isVariableDeclaration(declaration) || !declaration.initializer) return null;
  if (!ts.isArrayLiteralExpression(declaration.initializer)) return null;
  seen.add(declaration);
  return declaration.initializer;
}

function providerObject(object, cx) {
  const get = (n) => object.properties.find((p) => ts.isPropertyAssignment(p) && p.name.getText() === n)?.initializer;
  const provide = get('provide');
  const target = provide ? reference(provide, cx) : { name: object.getText(), symbolId: null, module: null, resolution: 'Unresolved', via: null };
  for (const how of ['useClass', 'useExisting', 'useFactory', 'useValue']) {
    const value = get(how);
    if (value) return { ...target, via: how === 'useClass' || how === 'useExisting' ? `${how} ${reference(value, cx).name}` : how };
  }
  return target;
}

/** One reference: `ProductCard`, `CommonModule`, `RouterModule.forRoot(routes)`, `forwardRef(() => X)`, `provideX()`. */
export function reference(expression, cx) {
  if (ts.isCallExpression(expression)) {
    const callee = expression.expression;
    const fn = angularExport(callee, cx);
    if (fn?.name === 'forwardRef' && expression.arguments[0] && ts.isArrowFunction(expression.arguments[0]) && !ts.isBlock(expression.arguments[0].body))
      return { ...reference(expression.arguments[0].body, cx), via: 'forwardRef' };
    if (ts.isPropertyAccessExpression(callee))
      return { ...reference(callee.expression, cx), via: `${callee.name.text}()` }; // RouterModule.forRoot(...)
    return { ...reference(callee, cx), via: 'call' }; // provideHttpClient(...)
  }

  const r = resolve(expression, cx);
  if (r?.declaration) {
    const module = moduleOf(r.declaration, cx);
    const symbolId = module === null ? topLevelId(r.declaration, cx) : null;
    return { name: r.name, symbolId, module, resolution: module === null ? 'Solution' : 'External', via: null };
  }
  if (r?.module) return { name: r.name, symbolId: null, module: r.module, resolution: 'Unresolved', via: null };
  return { name: expression.getText(), symbolId: null, module: null, resolution: 'Unresolved', via: null };
}

/** The node's ID when it is a top-level declaration of a workspace source file. */
function topLevelId(declaration, cx) {
  const sourceFile = declaration.getSourceFile();
  const statement = ts.isVariableDeclaration(declaration) ? declaration.parent?.parent : declaration;
  if (!statement || statement.parent !== sourceFile) return null;
  const name = declaration.name && ts.isIdentifier(declaration.name) ? declaration.name.text : 'default';
  return `${cx.rel(sourceFile.fileName)}#${name}`;
}

// ====================================================================== resolution

/**
 * Resolves an identifier (or namespace access like `ng.Component`) through imports and aliases.
 * @returns {{ name: string, declaration: ts.Node|null, module: string|null, typed: boolean } | null}
 *   declaration set when the type checker found it; otherwise module = the import's module specifier.
 */
export function resolve(expression, cx) {
  const node = ts.isPropertyAccessExpression(expression) ? expression.name : expression;
  if (!ts.isIdentifier(node)) return null;
  let symbol = cx.checker.getSymbolAtLocation(node);
  if (!symbol) return syntacticNamespace(expression, cx);
  if (symbol.flags & ts.SymbolFlags.Alias) {
    const target = cx.checker.getAliasedSymbol(symbol);
    if (target?.declarations?.length) return { name: target.name, declaration: target.declarations[0], module: null, typed: true };
    // The import could not be resolved (e.g. node_modules missing): read the import declaration instead.
    const specifier = symbol.declarations?.find(ts.isImportSpecifier);
    if (specifier) {
      const importDeclaration = specifier.parent.parent.parent;
      return { name: (specifier.propertyName ?? specifier.name).text, declaration: null, module: importDeclaration.moduleSpecifier.text, typed: false };
    }
    return null;
  }
  return symbol.declarations?.length ? { name: symbol.name, declaration: symbol.declarations[0], module: null, typed: true } : null;
}

/** `ng.Component` where `import * as ng from '@angular/core'` could not be resolved. */
function syntacticNamespace(expression, cx) {
  if (!ts.isPropertyAccessExpression(expression) || !ts.isIdentifier(expression.expression)) return null;
  const symbol = cx.checker.getSymbolAtLocation(expression.expression);
  const ns = symbol?.declarations?.find(ts.isNamespaceImport);
  return ns ? { name: expression.name.text, declaration: null, module: ns.parent.parent.moduleSpecifier.text, typed: false } : null;
}

/** When the expression resolves to an export of @angular/core: { name: its exported name, typed }. */
function angularExport(expression, cx) {
  return exportOf(expression, cx, ANGULAR_CORE);
}

/** When the expression resolves to an export of the npm package `module`: { name: its exported name, typed }. */
export function exportOf(expression, cx, module) {
  if (!expression) return null;
  const r = resolve(expression, cx);
  if (!r) return null;
  if (r.declaration) return moduleOf(r.declaration, cx) === module ? { name: r.name, typed: true } : null;
  return r.module === module ? { name: r.name, typed: false } : null;
}

/** null for workspace sources; the npm package name for declarations under node_modules; "typescript" for lib files. */
export function moduleOf(declaration, cx) {
  const sourceFile = declaration.getSourceFile();
  const segments = path.resolve(sourceFile.fileName).split(path.sep);
  const index = segments.lastIndexOf('node_modules');
  if (index >= 0) return segments[index + 1]?.startsWith('@') ? `${segments[index + 1]}/${segments[index + 2]}` : segments[index + 1];
  if (cx.program.isSourceFileDefaultLibrary(sourceFile)) return 'typescript';
  return cx.rel(sourceFile.fileName).startsWith('..') ? 'external' : null;
}

function heritage(node, keyword, cx) {
  const clause = node.heritageClauses?.find((h) => h.token === keyword);
  return clause ? clause.types.map((t) => reference(t.expression, cx)) : [];
}

// ====================================================================== small helpers

export const calleeOf = (expression) => (ts.isCallExpression(expression) ? expression.expression : expression);
const hasModifier = (node, kind) => (ts.canHaveModifiers(node) ? ts.getModifiers(node) ?? [] : []).some((m) => m.kind === kind);
const accessOf = (node) => (hasModifier(node, ts.SyntaxKind.PrivateKeyword) ? 'private' : hasModifier(node, ts.SyntaxKind.ProtectedKeyword) ? 'protected' : 'public');
const memberName = (name) => (ts.isIdentifier(name) || ts.isPrivateIdentifier(name) || ts.isStringLiteral(name) || ts.isNumericLiteral(name) ? name.text : `[${name.getText()}]`);
export const line = (node) => node.getSourceFile().getLineAndCharacterOfPosition(node.getStart()).line + 1;

export function location(node, cx) {
  const sourceFile = node.getSourceFile();
  return {
    path: cx.rel(sourceFile.fileName),
    startLine: sourceFile.getLineAndCharacterOfPosition(node.getStart()).line + 1,
    endLine: sourceFile.getLineAndCharacterOfPosition(node.getEnd()).line + 1,
  };
}

function majorOf(version) {
  if (typeof version !== 'string') return null;
  // A version or range such as "21.0.0", "^21.0.0", "~5.9.2", ">=19": skip the operator, read the leading number.
  let start = 0;
  while (start < version.length && (version[start] < '0' || version[start] > '9')) start++;
  const major = Number.parseInt(version.slice(start).split('.')[0], 10);
  return Number.isNaN(major) ? null : major;
}
