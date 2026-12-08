#!/usr/bin/env node
// AppGraph frontend analyzer. Usage: node src/cli.mjs analyze <workspaceDir>
//
// Prints exactly one JSON document to stdout:
//   { contractVersion, tool: { name, version, typescript }, command, result, diagnostics }
// result = workspace discovery (7a) + files and symbols (7b) + injections, calls, routes, navigations, bootstrap (7c)
//          + templates, template usages, template calls, template pipes, routerLink navigations (7d)
//          + HTTP calls with URLs folded per build configuration, URL-rewriting interceptors (7e).
// Analysis problems are reported as diagnostics (exit code 0). A non-zero exit code means the tool itself failed;
// AppGraph.FrontendAnalysis then reports stderr as a diagnostic.
import { readFileSync } from 'node:fs';
import ts from 'typescript';
import { discover } from './discover.mjs';
import { extractHttp } from './http.mjs';
import { extractRelationships } from './relationships.mjs';
import { extractSymbols } from './symbols.mjs';
import { extractTemplates } from './templates.mjs';

/** Bump when the JSON shape changes incompatibly; AppGraph.FrontendAnalysis checks it. */
export const CONTRACT_VERSION = 5;

function analyze(workspaceDir) {
  const diagnostics = [];
  const discovery = discover(workspaceDir, diagnostics);
  const extracted = extractSymbols(discovery.root, discovery.result, discovery.programs, diagnostics);
  const relationships = extractRelationships(extracted, diagnostics);
  const templates = extractTemplates(extracted, relationships, diagnostics);
  const http = extractHttp(extracted, discovery, diagnostics);
  return { result: { ...discovery.result, files: extracted.files, symbols: extracted.symbols, ...relationships, ...templates, ...http }, diagnostics };
}

const commands = { analyze };

const [, , command, workspaceDir] = process.argv;
if (!commands[command] || !workspaceDir) {
  process.stderr.write(`usage: appgraph-ts <${Object.keys(commands).join('|')}> <workspaceDir>\n`);
  process.exit(2);
}

const pkg = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
const { result, diagnostics } = commands[command](workspaceDir);
const output = {
  contractVersion: CONTRACT_VERSION,
  tool: { name: pkg.name, version: pkg.version, typescript: ts.version },
  command,
  result,
  diagnostics,
};
process.stdout.write(JSON.stringify(output, null, 2) + '\n');
