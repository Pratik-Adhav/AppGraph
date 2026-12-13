// Stage 7e: HTTP calls of an Angular workspace and their URLs, folded to constants per build configuration.
//
// An HTTP call is a call the type checker resolves to a method of Angular's HttpClient (or, without type information, a
// call on a value whose declared type is HttpClient imported from @angular/common/http). fetch() calls are recorded too.
// URLs are evaluated statically: literals, template strings, '+', const variables, object-literal constants
// (environment.apiUrl) and readonly-in-practice class fields (this.baseUrl), across files. Each build configuration
// applies its fileReplacements, as the Angular build does, so environment.ts can become environment.development.ts.
// Anything else stays a typed placeholder ({id:number}); nothing is guessed. Matching URLs to backend endpoints is done
// by AppGraph.FrontendAnalysis, which knows the backend's routes.
import path from 'node:path';
import ts from 'typescript';
import { ordinal } from './discover.mjs';
import { shorten } from './relationships.mjs';
import { exportOf, line, location, moduleOf, resolve } from './symbols.mjs';

const COMMON = '@angular/common';
const COMMON_HTTP = '@angular/common/http'; // module specifier, used when @angular/common is not installed
const VERBS = new Map([['get', 'GET'], ['post', 'POST'], ['put', 'PUT'], ['delete', 'DELETE'], ['patch', 'PATCH'], ['head', 'HEAD'],
  ['options', 'OPTIONS'], ['jsonp', 'GET']]);
const BODY_VERBS = new Set(['post', 'put', 'patch']);

/**
 * @param {object} extracted extractSymbols() result (contexts, nodeIds, files)
 * @param {object} discovery discover() result (projects with configurations and fileReplacements)
 * @param {object[]} diagnostics shared list
 */
export function extractHttp(extracted, discovery, diagnostics) {
  const { contexts, nodeIds, files } = extracted;
  const root = discovery.root;
  const diag = (severity, code, message, project = null, loc = null) =>
    diagnostics.push({ severity, code, message: message.split(root + path.sep).join(''), project, location: loc });
  const projectsOfFile = new Map(files.map((f) => [f.path, f.projects]));
  const projectByName = new Map(discovery.result.projects.map((p) => [p.name, p]));

  // Build configurations per project, each with its replacement map (absolute replaced file -> absolute replacement).
  const configurationsOf = (projectName) => {
    const project = projectByName.get(projectName);
    const base = project?.fileReplacements ?? [];
    const configurations = project?.configurations?.length ? project.configurations : [{ name: null, fileReplacements: [] }];
    return configurations.map((c) => ({
      name: c.name,
      replacements: new Map([...base, ...c.fileReplacements].map((r) => [path.resolve(root, r.replace), path.resolve(root, r.with)])),
    }));
  };

  const calls = [];
  const rewrites = [];
  for (const file of [...contexts.keys()].sort(ordinal)) {
    const cx = contexts.get(file);
    const visit = (node) => {
      if (ts.isCallExpression(node)) {
        const http = httpCall(node, cx);
        if (http) {
          const from = ownerOf(node, nodeIds, cx);
          const urls = [];
          for (const projectName of projectsOfFile.get(file) ?? []) {
            for (const configuration of configurationsOf(projectName)) {
              const parts = http.url ? fold(http.url, { cx, contexts, configuration, depth: 0, seen: new Set() }) : [];
              urls.push({ project: projectName, configuration: configuration.name, parts: merge(parts), pattern: pattern(parts), complete: parts.every((p) => !p.dynamic) });
            }
          }
          calls.push({ from, line: line(node), client: http.client, method: http.method, responseType: http.responseType, hasBody: http.hasBody, urls });
        }
        if (isUrlRewrite(node, cx)) {
          const from = ownerOf(node, nodeIds, cx);
          rewrites.push({ from, line: line(node) });
          diag('Info', 'FE152', `'${from.split('#').pop()}' rewrites request URLs (req.clone({ url })): requests may reach a different URL than the one in the calling code.`, cx.project, location(node, cx));
        }
      }
      ts.forEachChild(node, visit);
    };
    visit(cx.sourceFile);
  }
  return { httpCalls: calls, urlRewrites: rewrites };
}

function ownerOf(node, nodeIds, cx) {
  for (let n = node; n; n = n.parent) {
    const id = nodeIds.get(n);
    if (id) return id;
  }
  return cx.file;
}

// ====================================================================== detection

/** { client, method, url, responseType, hasBody } for an HttpClient or fetch call; null otherwise. */
function httpCall(node, cx) {
  const callee = node.expression;

  // fetch(url, { method })
  if (ts.isIdentifier(callee) && callee.text === 'fetch') {
    const declaration = cx.checker.getResolvedSignature(node)?.declaration;
    if (declaration && moduleOf(declaration, cx) === 'typescript') {
      const init = node.arguments[1] && ts.isObjectLiteralExpression(node.arguments[1]) ? node.arguments[1] : null;
      const method = init?.properties.find((p) => ts.isPropertyAssignment(p) && p.name.getText() === 'method')?.initializer;
      return { client: 'Fetch', method: method ? literalText(method)?.toUpperCase() ?? null : init && hasProperty(init, 'method') ? null : 'GET',
        url: node.arguments[0] ?? null, responseType: null, hasBody: !!init && hasProperty(init, 'body') };
    }
    return null;
  }

  if (!ts.isPropertyAccessExpression(callee)) return null;
  const name = callee.name.text;
  if (!VERBS.has(name) && name !== 'request') return null;
  if (!isHttpClientMethod(node, callee, cx)) return null;
  const responseType = node.typeArguments?.[0]?.getText() ?? null;

  if (name !== 'request') {
    return { client: 'HttpClient', method: VERBS.get(name), url: node.arguments[0] ?? null, responseType, hasBody: BODY_VERBS.has(name) && node.arguments.length > 1 };
  }
  // request('GET', url, options) or request(new HttpRequest('GET', url, body))
  let [first, second] = node.arguments;
  if (first && ts.isNewExpression(first) && exportOf(first.expression, cx, COMMON)?.name === 'HttpRequest' || first && ts.isNewExpression(first) && exportOf(first.expression, cx, COMMON_HTTP)?.name === 'HttpRequest') {
    const args = first.arguments ?? [];
    return { client: 'HttpClient', method: args[0] ? literalText(args[0])?.toUpperCase() ?? null : null, url: args[1] ?? null, responseType, hasBody: args.length > 2 };
  }
  return { client: 'HttpClient', method: first ? literalText(first)?.toUpperCase() ?? null : null, url: second ?? null, responseType,
    hasBody: !!node.arguments[2] && ts.isObjectLiteralExpression(node.arguments[2]) && hasProperty(node.arguments[2], 'body') };
}

/** The call resolves to a method of HttpClient (@angular/common), or the receiver is declared/injected as HttpClient. */
function isHttpClientMethod(node, callee, cx) {
  const declaration = cx.checker.getResolvedSignature(node)?.declaration;
  if (declaration && !ts.isJSDocSignature(declaration)) {
    const owner = declaration.parent;
    return moduleOf(declaration, cx) === COMMON && ts.isClassDeclaration(owner) && owner.name?.text === 'HttpClient';
  }
  return isDeclaredAs(callee.expression, cx, 'HttpClient', [COMMON, COMMON_HTTP]);
}

/** Without type information: the receiver's declaration is annotated with, or initialized by inject() of, the class. */
function isDeclaredAs(receiver, cx, className, modules) {
  const is = (e) => modules.some((m) => exportOf(e, cx, m)?.name === className);
  const name = ts.isPropertyAccessExpression(receiver) ? receiver.name : ts.isIdentifier(receiver) ? receiver : null;
  const symbol = name ? cx.checker.getSymbolAtLocation(name) : null;
  for (const d of symbol?.declarations ?? []) {
    if ((ts.isPropertyDeclaration(d) || ts.isParameter(d) || ts.isVariableDeclaration(d)) && d.type && ts.isTypeReferenceNode(d.type))
      return is(ts.isQualifiedName(d.type.typeName) ? d.type.typeName.right : d.type.typeName);
    if ((ts.isPropertyDeclaration(d) || ts.isVariableDeclaration(d)) && d.initializer && ts.isCallExpression(d.initializer)
        && exportOf(d.initializer.expression, cx, '@angular/core')?.name === 'inject' && d.initializer.arguments[0])
      return is(d.initializer.arguments[0]);
  }
  return false;
}

/** req.clone({ url: ... }) on an HttpRequest: an interceptor that changes where requests go. */
function isUrlRewrite(node, cx) {
  const callee = node.expression;
  if (!ts.isPropertyAccessExpression(callee) || callee.name.text !== 'clone') return false;
  const update = node.arguments[0];
  if (!update || !ts.isObjectLiteralExpression(update) || !update.properties.some((p) => p.name?.getText() === 'url')) return false;
  const type = cx.checker.getTypeAtLocation(callee.expression);
  const declaration = type.getSymbol()?.declarations?.[0];
  if (declaration) return moduleOf(declaration, cx) === COMMON && type.getSymbol().name === 'HttpRequest';
  return isDeclaredAs(callee.expression, cx, 'HttpRequest', [COMMON, COMMON_HTTP]);
}

const hasProperty = (object, name) => object.properties.some((p) => p.name?.getText() === name);
const literalText = (e) => (ts.isStringLiteral(e) || ts.isNoSubstitutionTemplateLiteral(e) ? e.text : null);

// ====================================================================== constant folding

/**
 * Evaluates a URL expression to parts: { text, dynamic: false } for known text, { text, dynamic: true, type } for values
 * only known at run time (type: number, string, boolean, or the checker's type text).
 */
function fold(expression, fx) {
  const e = unwrap(expression);
  if (fx.depth > 30) return [dynamic(e, fx)];
  const next = { ...fx, depth: fx.depth + 1 };

  if (ts.isStringLiteral(e) || ts.isNoSubstitutionTemplateLiteral(e)) return [{ text: e.text, dynamic: false }];
  if (ts.isNumericLiteral(e)) return [{ text: e.text, dynamic: false }];
  if (ts.isTemplateExpression(e)) {
    const parts = [{ text: e.head.text, dynamic: false }];
    for (const span of e.templateSpans) parts.push(...fold(span.expression, next), { text: span.literal.text, dynamic: false });
    return parts;
  }
  if (ts.isBinaryExpression(e) && e.operatorToken.kind === ts.SyntaxKind.PlusToken) return [...fold(e.left, next), ...fold(e.right, next)];
  if (ts.isIdentifier(e)) return foldDeclaration(e, resolveFor(e, fx), next) ?? [dynamic(e, fx)];
  if (ts.isPropertyAccessExpression(e)) return foldProperty(e, next) ?? [dynamic(e, fx)];
  return [dynamic(e, fx)];
}

/** `obj.prop` on an object-literal constant (environment.apiUrl), or `this.field` with a constant value. */
function foldProperty(e, fx) {
  const name = e.name.text;
  if (e.expression.kind === ts.SyntaxKind.ThisKeyword) {
    const symbol = fx.cx.checker.getSymbolAtLocation(e.name);
    const declaration = symbol?.declarations?.find(ts.isPropertyDeclaration);
    if (!declaration?.initializer || fx.seen.has(declaration) || isAssignedOutsideInitializer(declaration, name)) return null;
    return within(declaration, fx, (dfx) => fold(declaration.initializer, dfx));
  }
  const object = objectLiteralOf(e.expression, fx);
  if (!object) return null;
  const property = object.node.properties.find((p) => ts.isPropertyAssignment(p) && p.name.getText() === name);
  if (!property) return null;
  return fold(property.initializer, { ...fx, cx: object.cx });
}

/** The object literal a `const` (possibly in a replaced environment file) is initialized with. */
function objectLiteralOf(expression, fx) {
  const e = unwrap(expression);
  if (ts.isObjectLiteralExpression(e)) return { node: e, cx: fx.cx };
  if (ts.isPropertyAccessExpression(e)) { // nested: config.api.url
    const outer = objectLiteralOf(e.expression, fx);
    const p = outer?.node.properties.find((x) => ts.isPropertyAssignment(x) && x.name.getText() === e.name.text);
    return p ? objectLiteralOf(p.initializer, { ...fx, cx: outer.cx }) : null;
  }
  if (!ts.isIdentifier(e)) return null;
  const r = resolveFor(e, fx);
  if (!r || !ts.isVariableDeclaration(r.declaration) || !isConst(r.declaration) || !r.declaration.initializer) return null;
  const init = unwrap(r.declaration.initializer);
  return ts.isObjectLiteralExpression(init) ? { node: init, cx: r.cx } : null;
}

function foldDeclaration(identifier, r, fx) {
  if (!r) return null;
  const d = r.declaration;
  if (ts.isParameter(d)) return [dynamic(identifier, fx)];
  if (ts.isVariableDeclaration(d) && isConst(d) && d.initializer && !fx.seen.has(d))
    return within(d, { ...fx, cx: r.cx }, (dfx) => fold(d.initializer, dfx));
  return null;
}

/**
 * Resolves an identifier to its declaration, applying the configuration's file replacements: a declaration in a replaced
 * file is looked up, by export name, in the replacement file instead.
 */
function resolveFor(identifier, fx) {
  const r = resolve(identifier, fx.cx);
  const declaration = r?.declaration;
  if (!declaration) return null;
  const file = path.resolve(declaration.getSourceFile().fileName);
  const replacement = fx.configuration.replacements.get(file);
  const ownCx = fx.contexts.get(fx.cx.rel(file));
  if (!replacement) return ownCx ? { declaration, cx: ownCx } : null;

  const rcx = fx.contexts.get(fx.cx.rel(replacement));
  if (!rcx) return ownCx ? { declaration, cx: ownCx } : null; // the replacement file is missing (FE105): the original applies
  const moduleSymbol = rcx.checker.getSymbolAtLocation(rcx.sourceFile);
  let exported = moduleSymbol ? rcx.checker.getExportsOfModule(moduleSymbol).find((s) => s.escapedName === r.name) : null;
  if (exported && exported.flags & ts.SymbolFlags.Alias) exported = rcx.checker.getAliasedSymbol(exported);
  const replaced = exported?.declarations?.[0];
  return replaced ? { declaration: replaced, cx: rcx } : null;
}

function within(declaration, fx, fn) {
  const seen = new Set(fx.seen);
  seen.add(declaration);
  return fn({ ...fx, seen });
}

/** A field assigned anywhere but its initializer (e.g. `this.baseUrl = ...` in a method) is not a constant. */
function isAssignedOutsideInitializer(declaration, name) {
  const cls = declaration.parent;
  let assigned = false;
  const visit = (n) => {
    if (assigned) return;
    if (ts.isBinaryExpression(n) && n.operatorToken.kind === ts.SyntaxKind.EqualsToken && ts.isPropertyAccessExpression(n.left)
        && n.left.expression.kind === ts.SyntaxKind.ThisKeyword && n.left.name.text === name) assigned = true;
    ts.forEachChild(n, visit);
  };
  cls.members.forEach((m) => { if (m !== declaration) visit(m); });
  return assigned;
}

const isConst = (d) => ts.isVariableDeclarationList(d.parent) && (d.parent.flags & ts.NodeFlags.Const) !== 0;

function dynamic(e, fx) {
  let type = null;
  try {
    const t = fx.cx.checker.getTypeAtLocation(e);
    type = t.flags & ts.TypeFlags.NumberLike ? 'number' : t.flags & ts.TypeFlags.StringLike ? 'string'
      : t.flags & ts.TypeFlags.BooleanLike ? 'boolean' : t.flags & (ts.TypeFlags.Any | ts.TypeFlags.Unknown) ? null : fx.cx.checker.typeToString(t);
  } catch {
    type = null;
  }
  return { text: shorten(e.getText()), dynamic: true, type };
}

const unwrap = (e) => {
  while (e && (ts.isParenthesizedExpression(e) || ts.isAsExpression(e) || ts.isNonNullExpression(e) || ts.isTypeAssertionExpression(e) || ts.isSatisfiesExpression(e))) e = e.expression;
  return e;
};

/** Adjacent literal parts joined (readable, and what the matcher consumes). */
function merge(parts) {
  const result = [];
  for (const p of parts) {
    const last = result[result.length - 1];
    if (!p.dynamic && last && !last.dynamic) last.text += p.text;
    else if (p.dynamic || p.text !== '') result.push({ ...p });
  }
  return result;
}

function pattern(parts) {
  return merge(parts).map((p) => (p.dynamic ? `{${p.text}${p.type ? `:${p.type}` : ''}}` : p.text)).join('');
}
