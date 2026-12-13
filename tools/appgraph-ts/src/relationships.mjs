// Stage 7c: relationships inside the TypeScript code of an Angular workspace.
//
// - injections: constructor parameters of Angular classes (@Inject token or declared type) and every inject() call;
// - calls: each call / `new` resolved by the type checker to the member or function it targets (or to an npm package);
// - routes: route configurations found where Angular mounts them (provideRouter, RouterModule.forRoot/forChild,
//   loadChildren), with full paths, components, lazy targets, guards, resolvers and redirects;
// - navigations: router.navigate / navigateByUrl targets matched to routes the way the Angular router does;
// - bootstrap: bootstrapApplication / bootstrapModule.
// Everything is resolved through the type checker (or, without node_modules, through import declarations); never by text.
import path from 'node:path';
import ts from 'typescript';
import { ordinal } from './discover.mjs';
import { exportOf, line, location, moduleOf, reference, resolve } from './symbols.mjs';

const CORE = '@angular/core';
const ROUTER = '@angular/router';
const BROWSER = '@angular/platform-browser';
const BROWSER_DYNAMIC = '@angular/platform-browser-dynamic';
const DI_FLAGS = ['Optional', 'Self', 'SkipSelf', 'Host'];
const GUARD_KEYS = ['canActivate', 'canActivateChild', 'canDeactivate', 'canMatch', 'canLoad'];

/**
 * @param {{ symbols: object[], nodeIds: Map<ts.Node, string>, contexts: Map<string, object> }} extracted from extractSymbols()
 * @param {object[]} diagnostics shared list
 */
export function extractRelationships(extracted, diagnostics) {
  const { symbols, nodeIds, contexts } = extracted;
  const angularClasses = new Set(symbols.filter((s) => s.angular).map((s) => s.id));
  const anyContext = contexts.values().next().value;
  const diag = (severity, code, message, project = null, loc = null) =>
    diagnostics.push({ severity, code, message: anyContext ? message.split(anyContext.root + path.sep).join('') : message, project, location: loc });

  const st = {
    nodeIds, contexts, angularClasses, diag,
    injections: [], calls: new Map(), navigationSites: [], bootstrap: [],
    mounts: [], childRoutesByModule: new Map(), unresolvedCalls: 0,
  };

  for (const file of [...contexts.keys()].sort(ordinal)) {
    const cx = contexts.get(file);
    const visit = (node, inDecorator) => {
      if (ts.isDecorator(node)) inDecorator = true;
      if (ts.isConstructorDeclaration(node)) constructorInjections(node, cx, st);
      if (ts.isCallExpression(node) || ts.isNewExpression(node)) call(node, cx, st, inDecorator);
      ts.forEachChild(node, (child) => visit(child, inDecorator));
    };
    visit(cx.sourceFile, false);
  }

  const routes = buildRoutes(st);
  const navigations = st.navigationSites.map((n) => matchNavigation(n, routes, st));

  if (st.unresolvedCalls > 0)
    diag('Info', 'FE133', `${st.unresolvedCalls} call site(s) could not be resolved by the type checker (untyped values or missing type information); they are listed as Unresolved.`);

  const calls = [...st.calls.values()]
    .map((c) => ({ ...c, lines: [...c.lines].sort((a, b) => a - b) }))
    .sort((a, b) => ordinal(a.from, b.from) || ordinal(key(a.target), key(b.target)) || ordinal(a.kind, b.kind));
  return {
    injections: st.injections.sort((a, b) => ordinal(a.symbol, b.symbol) || a.line - b.line),
    calls,
    routes,
    navigations,
    bootstrap: st.bootstrap,
  };
}

const key = (t) => `${t.resolution}|${t.symbolId ?? ''}|${t.module ?? ''}|${t.name}`;

// ====================================================================== owners and targets

/** ID of the innermost symbol or member containing the node; the file path for module-level code. */
function ownerOf(node, cx) {
  for (let n = node; n; n = n.parent) {
    const id = cx.nodeIds.get(n);
    if (id) return id;
  }
  return cx.file;
}

/** `file#Class.member` → `file#Class`; `file#fn` → itself; a file path (module scope) → itself. */
function symbolOf(id) {
  const hash = id.indexOf('#');
  if (hash < 0) return id;
  const dot = id.indexOf('.', hash);
  return dot < 0 ? id : id.slice(0, dot);
}

/** The target of a call, resolved from the checker's declaration of the called signature. */
function targetOf(declaration, cx, st) {
  const module = moduleOf(declaration, cx);
  if (module !== null) return { name: qualifiedName(declaration), symbolId: null, module, resolution: 'External' };

  // A workspace declaration: itself, or the variable an arrow function is assigned to, or a class (implicit constructor).
  let node = declaration;
  if ((ts.isArrowFunction(node) || ts.isFunctionExpression(node)) && ts.isVariableDeclaration(node.parent)) node = node.parent;
  const id = st.nodeIds.get(node);
  if (id) return { name: qualifiedName(declaration), symbolId: id, module: null, resolution: 'Solution' };

  // Declared inside another symbol (a local function, an object-literal method): not addressable by ID.
  const container = ownerOf(declaration, contextOfNode(declaration, cx, st) ?? cx);
  return { name: qualifiedName(declaration), symbolId: container, module: null, resolution: 'Local' };
}

function contextOfNode(node, cx, st) {
  const file = cx.rel(node.getSourceFile().fileName);
  return st.contexts.get(file);
}

/** `HttpClient.get`, `Math.min`, `ProductService.getProducts`, `inject`, `ProductList` (constructor). */
function qualifiedName(declaration) {
  const own = declaration.name && (ts.isIdentifier(declaration.name) || ts.isPrivateIdentifier(declaration.name)) ? declaration.name.text
    : ts.isConstructorDeclaration(declaration) || ts.isConstructSignatureDeclaration(declaration) ? 'constructor' : null;
  if (ts.isClassDeclaration(declaration)) return declaration.name?.text ?? 'default';
  if ((ts.isArrowFunction(declaration) || ts.isFunctionExpression(declaration)) && ts.isVariableDeclaration(declaration.parent))
    return declaration.parent.name.getText();
  const container = declaration.parent;
  const containerName = container && (ts.isClassDeclaration(container) || ts.isInterfaceDeclaration(container) || ts.isClassExpression(container)) && container.name
    ? container.name.text : null;
  if (own === null) return containerName ?? '(anonymous)';
  return containerName ? `${containerName}.${own}` : own;
}

// ====================================================================== calls and the recognitions on them

function call(node, cx, st, inDecorator) {
  if (ts.isCallExpression(node) && node.expression.kind === ts.SyntaxKind.ImportKeyword) return; // import(): routes
  const callee = node.expression;

  if (ts.isCallExpression(node)) recognize(node, callee, cx, st);
  if (inDecorator) return; // decorator metadata (imports: [RouterModule.forRoot(...)]) is recognized, not a call site

  const from = ownerOf(node, cx);
  const signature = cx.checker.getResolvedSignature(node);
  let declaration = signature?.declaration && !ts.isJSDocSignature(signature.declaration) ? signature.declaration : null;
  // `new X()` on a class without an explicit constructor has no constructor declaration: the class itself is the target.
  if (!declaration && ts.isNewExpression(node)) {
    const r = ts.isIdentifier(callee) || ts.isPropertyAccessExpression(callee) ? resolve(callee, cx) : null;
    if (r?.declaration && ts.isClassDeclaration(r.declaration)) declaration = r.declaration;
  }
  let target;
  if (declaration) {
    target = targetOf(declaration, cx, st);
    // A call through a function-typed value (next(req) with next: HttpHandlerFn) has no named declaration: name it by the callee.
    if (target.name === '(anonymous)') target = { ...target, name: shorten(callee.getText()) };
  } else {
    const r = ts.isIdentifier(callee) || ts.isPropertyAccessExpression(callee) ? resolve(callee, cx) : null;
    if (r?.module) target = { name: r.name, symbolId: null, module: r.module, resolution: 'Unresolved' };
    else {
      st.unresolvedCalls++;
      target = { name: shorten(callee.getText()), symbolId: null, module: null, resolution: 'Unresolved' };
    }
  }

  const kind = ts.isNewExpression(node) ? 'New' : 'Call';
  // `new EventEmitter()` resolves to a construct signature, not a class: name the target by the type it creates.
  if (kind === 'New' && target.resolution === 'External') {
    const created = cx.checker.getTypeAtLocation(node).getSymbol()?.name;
    if (created) target = { ...target, name: created };
  }
  const k = `${from}|${kind}|${key(target)}`;
  if (!st.calls.has(k)) st.calls.set(k, { from, kind, target, lines: new Set() });
  st.calls.get(k).lines.add(line(node));
}

function recognize(node, callee, cx, st) {
  const at = line(node);

  // inject(Token, { optional: true })
  const fn = exportOf(callee, cx, CORE);
  if (fn?.name === 'inject' && node.arguments[0]) {
    const owner = ownerOf(node, cx);
    const options = node.arguments[1] && ts.isObjectLiteralExpression(node.arguments[1]) ? node.arguments[1] : null;
    const flag = (name) => options?.properties.some((p) => ts.isPropertyAssignment(p) && p.name.getText() === name && p.initializer.kind === ts.SyntaxKind.TrueKeyword);
    st.injections.push({
      symbol: symbolOf(owner), member: owner === symbolOf(owner) ? null : owner, kind: 'InjectFunction', parameter: null,
      token: reference(node.arguments[0], cx), optional: !!flag('optional'),
      flags: ['self', 'skipSelf', 'host'].filter(flag).map((f) => f[0].toUpperCase() + f.slice(1)), line: at,
    });
    return;
  }

  // bootstrapApplication(App, appConfig)
  if (exportOf(callee, cx, BROWSER)?.name === 'bootstrapApplication' && node.arguments[0]) {
    st.bootstrap.push({ file: cx.file, line: at, kind: 'Standalone', root: reference(node.arguments[0], cx),
      config: node.arguments[1] ? reference(node.arguments[1], cx) : null });
    return;
  }

  if (!ts.isPropertyAccessExpression(callee)) {
    if (exportOf(callee, cx, ROUTER)?.name === 'provideRouter' && node.arguments[0])
      st.mounts.push({ expression: node.arguments[0], cx, how: 'provideRouter' });
    return;
  }
  const method = callee.name.text;

  // platformBrowserDynamic().bootstrapModule(AppModule)
  if (method === 'bootstrapModule' && ts.isCallExpression(callee.expression) && node.arguments[0]) {
    const platform = exportOf(callee.expression.expression, cx, BROWSER_DYNAMIC) ?? exportOf(callee.expression.expression, cx, BROWSER);
    if (platform?.name === 'platformBrowserDynamic' || platform?.name === 'platformBrowser')
      st.bootstrap.push({ file: cx.file, line: at, kind: 'NgModule', root: reference(node.arguments[0], cx), config: null });
    return;
  }

  // RouterModule.forRoot(routes) / RouterModule.forChild(routes)
  if ((method === 'forRoot' || method === 'forChild') && node.arguments[0] && exportOf(callee.expression, cx, ROUTER)?.name === 'RouterModule') {
    if (method === 'forRoot') st.mounts.push({ expression: node.arguments[0], cx, how: 'RouterModule.forRoot' });
    else st.childRoutesByModule.set(symbolOf(ownerOf(node, cx)), { expression: node.arguments[0], cx });
    return;
  }

  // router.navigate([...]) / router.navigateByUrl('...')
  if ((method === 'navigate' || method === 'navigateByUrl') && isRouter(callee.expression, cx))
    st.navigationSites.push({ node, method, cx, from: ownerOf(node, cx), line: at });
}

/** The receiver is Angular's Router: by its type, or (without type information) by its declaration's annotation/inject(). */
function isRouter(receiver, cx) {
  const type = cx.checker.getTypeAtLocation(receiver);
  const declaration = type.getSymbol()?.declarations?.[0];
  if (declaration) return moduleOf(declaration, cx) === ROUTER && type.getSymbol().name === 'Router';

  const name = ts.isPropertyAccessExpression(receiver) ? receiver.name : ts.isIdentifier(receiver) ? receiver : null;
  const symbol = name ? cx.checker.getSymbolAtLocation(name) : null;
  for (const d of symbol?.declarations ?? []) {
    if ((ts.isPropertyDeclaration(d) || ts.isParameter(d) || ts.isVariableDeclaration(d)) && d.type && ts.isTypeReferenceNode(d.type))
      return exportOf(ts.isQualifiedName(d.type.typeName) ? d.type.typeName.right : d.type.typeName, cx, ROUTER)?.name === 'Router';
    if ((ts.isPropertyDeclaration(d) || ts.isVariableDeclaration(d)) && d.initializer && ts.isCallExpression(d.initializer)
        && exportOf(d.initializer.expression, cx, CORE)?.name === 'inject' && d.initializer.arguments[0])
      return exportOf(d.initializer.arguments[0], cx, ROUTER)?.name === 'Router';
  }
  return false;
}

// ====================================================================== constructor injection

function constructorInjections(node, cx, st) {
  const classId = st.nodeIds.get(node.parent);
  if (!classId || !st.angularClasses.has(classId) || !node.body) return;
  const member = st.nodeIds.get(node) ?? `${classId}.constructor`;
  for (const p of node.parameters) {
    const decorators = (ts.getDecorators(p) ?? []).map((d) => ({ d, r: exportOf(ts.isCallExpression(d.expression) ? d.expression.expression : d.expression, cx, CORE) }));
    const inject = decorators.find((x) => x.r?.name === 'Inject');
    const flags = decorators.filter((x) => x.r && DI_FLAGS.includes(x.r.name)).map((x) => x.r.name);
    let token = null;
    if (inject && ts.isCallExpression(inject.d.expression) && inject.d.expression.arguments[0]) token = reference(inject.d.expression.arguments[0], cx);
    else if (p.type && ts.isTypeReferenceNode(p.type)) token = reference(ts.isQualifiedName(p.type.typeName) ? p.type.typeName.right : p.type.typeName, cx);
    if (!token) {
      st.diag('Warning', 'FE137', `Constructor parameter '${p.name.getText()}' of '${classId.split('#')[1]}' has no class type and no @Inject token; what Angular injects is unknown.`,
        cx.project, location(p, cx));
      continue;
    }
    st.injections.push({ symbol: classId, member, kind: 'Constructor', parameter: p.name.getText(), token,
      optional: flags.includes('Optional'), flags: flags.filter((f) => f !== 'Optional'), line: line(p) });
  }
}

// ====================================================================== routes

function buildRoutes(st) {
  const routes = [];
  const ids = new Map();
  const visitedArrays = new Set();

  const uniqueId = (base) => {
    const n = (ids.get(base) ?? 0) + 1;
    ids.set(base, n);
    return n === 1 ? base : `${base}#${n}`;
  };

  const parseArray = (expression, cx, parent) => {
    const resolved = arrayOf(expression, cx, st);
    if (!resolved) {
      st.diag('Info', 'FE130', `Route configuration '${shorten(expression.getText())}' is not a statically known array; its routes are not analyzed.`, cx.project, location(expression, cx));
      return;
    }
    visitedArrays.add(resolved.array);
    for (const element of resolved.array.elements) {
      if (ts.isSpreadElement(element)) {
        parseArray(element.expression, resolved.cx, parent);
      } else {
        const object = objectOf(element, resolved.cx, st);
        if (object) parseRoute(object.node, object.cx, parent);
        else st.diag('Info', 'FE130', `Route '${shorten(element.getText())}' is not an object literal; it is not analyzed.`, resolved.cx.project, location(element, resolved.cx));
      }
    }
  };

  const parseRoute = (object, cx, parent) => {
    const props = new Map(object.properties.filter((p) => ts.isPropertyAssignment(p) && (ts.isIdentifier(p.name) || ts.isStringLiteral(p.name))).map((p) => [p.name.text, p.initializer]));
    const literal = (name) => {
      const e = props.get(name);
      return e && (ts.isStringLiteral(e) || ts.isNoSubstitutionTemplateLiteral(e)) ? e.text : null;
    };
    const path = literal('path');
    if (props.has('path') && path === null)
      st.diag('Info', 'FE130', `Route path '${shorten(props.get('path').getText())}' is not a string literal.`, cx.project, location(props.get('path'), cx));
    if (props.has('matcher'))
      st.diag('Info', 'FE130', 'A route uses a custom matcher; which URLs it matches is not analyzed.', cx.project, location(object, cx));

    const outlet = literal('outlet');
    const fullPath = parent.mounted && (path !== null || !props.has('path')) ? join(parent.fullPath, path ?? '') : null;
    const id = uniqueId(fullPath !== null
      ? `route:${fullPath}${outlet ? `(${outlet})` : ''}`
      : `route?:${cx.file}:${line(object)}`);

    const route = {
      id, path, fullPath, parent: parent.id, mounted: parent.mounted, definedIn: location(object, cx),
      component: props.has('component') ? reference(props.get('component'), cx) : null,
      loadComponent: null, loadChildren: null,
      redirectTo: null, redirectFullPath: null,
      pathMatch: literal('pathMatch') ?? 'prefix', outlet, title: literal('title'),
      guards: [], resolvers: [],
    };
    routes.push(route);

    if (props.has('loadComponent')) route.loadComponent = lazyTarget(props.get('loadComponent'), cx, st)?.ref ?? null;

    const redirect = props.get('redirectTo');
    if (redirect && (ts.isStringLiteral(redirect) || ts.isNoSubstitutionTemplateLiteral(redirect))) {
      route.redirectTo = redirect.text;
      route.redirectFullPath = fullPath === null ? null : redirect.text.startsWith('/') ? join('/', redirect.text) : join(parent.fullPath, redirect.text);
    } else if (redirect) {
      st.diag('Info', 'FE136', `redirectTo of route '${path ?? ''}' is ${ts.isArrowFunction(redirect) || ts.isFunctionExpression(redirect) ? 'a function' : 'not a string literal'}; its target is not evaluated.`, cx.project, location(redirect, cx));
    }

    for (const kind of GUARD_KEYS) {
      const list = props.get(kind);
      if (!list) continue;
      if (ts.isArrayLiteralExpression(list)) list.elements.forEach((e) => route.guards.push({ kind, ref: reference(e, cx) }));
      else st.diag('Info', 'FE130', `${kind} of route '${path ?? ''}' is not an array literal.`, cx.project, location(list, cx));
    }
    const resolvers = props.get('resolve');
    if (resolvers && ts.isObjectLiteralExpression(resolvers)) {
      for (const p of resolvers.properties)
        if (ts.isPropertyAssignment(p)) route.resolvers.push({ key: p.name.getText(), ref: reference(p.initializer, cx) });
    }

    const self = { id, fullPath, mounted: parent.mounted && fullPath !== null };
    if (props.has('children')) parseArray(props.get('children'), cx, self);

    if (props.has('loadChildren')) {
      const lazy = lazyTarget(props.get('loadChildren'), cx, st);
      if (lazy) {
        route.loadChildren = lazy.ref;
        const declaration = lazy.declaration;
        if (declaration && ts.isVariableDeclaration(declaration) && declaration.initializer) {
          parseArray(declaration.name, lazy.cx, self);
        } else if (declaration && ts.isClassDeclaration(declaration)) {
          const child = st.childRoutesByModule.get(lazy.ref.symbolId);
          if (child) parseArray(child.expression, child.cx, self);
          else st.diag('Warning', 'FE132', `loadChildren of route '${path ?? ''}' loads '${lazy.ref.name}', which has no RouterModule.forChild(...) routes.`, cx.project, location(props.get('loadChildren'), cx));
        }
      }
    }
  };

  for (const mount of st.mounts)
    parseArray(mount.expression, mount.cx, { id: null, fullPath: '/', mounted: true });

  // Route arrays typed Routes / Route[] that nothing mounts: listed without a full path.
  for (const file of [...st.contexts.keys()].sort(ordinal)) {
    const cx = st.contexts.get(file);
    for (const statement of cx.sourceFile.statements) {
      if (!ts.isVariableStatement(statement)) continue;
      for (const d of statement.declarationList.declarations) {
        const array = d.initializer && unwrap(d.initializer);
        if (!array || !ts.isArrayLiteralExpression(array) || visitedArrays.has(array) || !isRoutesType(d, cx)) continue;
        st.diag('Info', 'FE131', `Route array '${d.name.getText()}' is not mounted by provideRouter, RouterModule.forRoot or loadChildren; its full paths are unknown.`, cx.project, location(d, cx));
        parseArray(d.name, cx, { id: null, fullPath: null, mounted: false });
      }
    }
  }
  return routes;
}

function isRoutesType(declaration, cx) {
  let type = declaration.type;
  if (!type && declaration.initializer && ts.isSatisfiesExpression(declaration.initializer)) type = declaration.initializer.type;
  if (type && ts.isArrayTypeNode(type)) type = type.elementType;
  if (!type || !ts.isTypeReferenceNode(type)) return false;
  const name = exportOf(ts.isQualifiedName(type.typeName) ? type.typeName.right : type.typeName, cx, ROUTER)?.name;
  return name === 'Routes' || name === 'Route';
}

/** An array literal for a route configuration: inline, or a variable's initializer (in any workspace file). */
function arrayOf(expression, cx, st) {
  const e = unwrap(expression);
  if (ts.isArrayLiteralExpression(e)) return { array: e, cx };
  if (ts.isIdentifier(e)) {
    const r = resolve(e, cx);
    const d = r?.declaration;
    const dcx = d ? contextOfNode(d, cx, st) : null;
    if (d && dcx && ts.isVariableDeclaration(d) && d.initializer && ts.isArrayLiteralExpression(unwrap(d.initializer)))
      return { array: unwrap(d.initializer), cx: dcx };
  }
  return null;
}

function objectOf(expression, cx, st) {
  const e = unwrap(expression);
  if (ts.isObjectLiteralExpression(e)) return { node: e, cx };
  if (ts.isIdentifier(e)) {
    const d = resolve(e, cx)?.declaration;
    const dcx = d ? contextOfNode(d, cx, st) : null;
    if (d && dcx && ts.isVariableDeclaration(d) && d.initializer && ts.isObjectLiteralExpression(unwrap(d.initializer))) return { node: unwrap(d.initializer), cx: dcx };
  }
  return null;
}

const unwrap = (e) => {
  while (e && (ts.isAsExpression(e) || ts.isSatisfiesExpression(e) || ts.isParenthesizedExpression(e) || ts.isTypeAssertionExpression(e))) e = e.expression;
  return e;
};

/**
 * `() => import('./x').then((m) => m.X)` or `() => import('./x')` (default export): the exported declaration it loads,
 * resolved with TypeScript's module resolution and the target file's own exports (so re-exports are followed).
 */
function lazyTarget(expression, cx, st) {
  const fn = unwrap(expression);
  let body = fn && (ts.isArrowFunction(fn) || ts.isFunctionExpression(fn)) ? fn.body : null;
  if (body && ts.isBlock(body)) {
    const ret = body.statements.find(ts.isReturnStatement);
    body = ret?.expression ?? null;
  }
  body = body && unwrap(body);
  let importCall = null;
  let exportName = 'default';
  if (body && ts.isCallExpression(body) && body.expression.kind === ts.SyntaxKind.ImportKeyword) {
    importCall = body;
  } else if (body && ts.isCallExpression(body) && ts.isPropertyAccessExpression(body.expression) && body.expression.name.text === 'then'
             && ts.isCallExpression(body.expression.expression) && body.expression.expression.expression.kind === ts.SyntaxKind.ImportKeyword) {
    importCall = body.expression.expression;
    const picker = body.arguments[0] && unwrap(body.arguments[0]);
    let pick = picker && (ts.isArrowFunction(picker) || ts.isFunctionExpression(picker)) ? picker.body : null;
    if (pick && ts.isBlock(pick)) pick = pick.statements.find(ts.isReturnStatement)?.expression ?? null;
    pick = pick && unwrap(pick);
    if (pick && ts.isPropertyAccessExpression(pick)) exportName = pick.name.text;
    else if (pick && ts.isElementAccessExpression(pick) && ts.isStringLiteral(pick.argumentExpression)) exportName = pick.argumentExpression.text;
    else importCall = null;
  }
  const specifier = importCall?.arguments[0];
  if (!specifier || !(ts.isStringLiteral(specifier) || ts.isNoSubstitutionTemplateLiteral(specifier))) {
    st.diag('Info', 'FE130', `Lazy route target '${shorten(expression.getText())}' is not of the form () => import('...').then(m => m.X); it is not analyzed.`, cx.project, location(expression, cx));
    return null;
  }

  const resolved = ts.resolveModuleName(specifier.text, cx.sourceFile.fileName, cx.program.getCompilerOptions(), ts.sys).resolvedModule;
  const file = resolved ? cx.rel(resolved.resolvedFileName) : null;
  const tcx = file ? st.contexts.get(file) : null;
  const missing = (why) => {
    st.diag('Warning', 'FE132', `Lazy route target import('${specifier.text}')${exportName === 'default' ? '' : `.${exportName}`} ${why}.`, cx.project, location(expression, cx));
    return { ref: { name: exportName, symbolId: null, module: specifier.text, resolution: 'Unresolved', via: 'lazy' }, declaration: null, cx: null };
  };
  if (!tcx) return missing(resolved ? 'is outside the analyzed sources' : 'cannot be resolved to a file');

  const moduleSymbol = tcx.checker.getSymbolAtLocation(tcx.sourceFile);
  let exported = moduleSymbol ? tcx.checker.getExportsOfModule(moduleSymbol).find((s) => s.escapedName === exportName) : null;
  if (exported && exported.flags & ts.SymbolFlags.Alias) exported = tcx.checker.getAliasedSymbol(exported);
  const declaration = exported?.declarations?.[0];
  const symbolId = declaration ? st.nodeIds.get(declaration) : null;
  if (!declaration || !symbolId) return missing(`has no export '${exportName}' in ${file}`);
  return { ref: { name: exported.name === 'default' ? (declaration.name?.getText() ?? 'default') : exported.name, symbolId, module: null, resolution: 'Solution', via: 'lazy' },
    declaration, cx: contextOfNode(declaration, tcx, st) };
}

export function join(base, relative) {
  const segments = [...(base ?? '/').split('/'), ...relative.split('/')].filter((s) => s.length > 0);
  return '/' + segments.join('/');
}

// ====================================================================== navigation

function matchNavigation(site, routes, st) {
  const { node, method, cx, from } = site;
  const result = { from, method, pattern: null, routeId: null, resolution: 'Dynamic', line: site.line };
  const segments = method === 'navigate' ? commandSegments(node, cx, result) : urlSegments(node.arguments[0]);
  if (segments === null) {
    if (result.resolution === 'Dynamic')
      st.diag('Info', 'FE134', `${method}(${shorten(node.arguments.map((a) => a.getText()).join(', '))}): the target URL is not statically known.`, cx.project, location(node, cx));
    return result;
  }
  result.pattern = '/' + segments.map((s) => (s.dynamic ? `{${s.text}}` : s.text)).join('/');
  if (result.resolution === 'Relative') {
    st.diag('Info', 'FE134', `${method} to '${result.pattern}' is relative (relativeTo); the route it reaches depends on the current route.`, cx.project, location(node, cx));
    return result;
  }

  Object.assign(result, routeFor(segments, routes));
  if (result.resolution === 'Unmatched')
    st.diag('Warning', 'FE135', `${method} to '${result.pattern}' matches no route.`, cx.project, location(node, cx));
  return result;
}

/**
 * The route an absolute URL reaches. The Angular router tries routes in configuration order, depth first; a route is a
 * navigation target when it shows a component (or lazy component) or redirects.
 * @param {{ text: string, dynamic: boolean }[]} segments
 * @returns {{ routeId: string|null, resolution: 'Matched'|'Wildcard'|'Unmatched' }}
 */
export function routeFor(segments, routes) {
  for (const route of routes) {
    if (!route.mounted || route.fullPath === null || !(route.component || route.loadComponent || route.redirectTo !== null)) continue;
    const routeSegments = route.fullPath.split('/').filter((s) => s.length > 0);
    const prefix = route.redirectTo !== null && route.pathMatch !== 'full';
    if (matches(routeSegments, segments, prefix))
      return { routeId: route.id, resolution: routeSegments.includes('**') ? 'Wildcard' : 'Matched' };
  }
  return { routeId: null, resolution: 'Unmatched' };
}

/** A URL path written as text (routerLink="/a/b?x=1"): segments, without query and fragment. */
export function textSegments(text) {
  const cut = Math.min(...['?', '#'].map((c) => (text.indexOf(c) < 0 ? text.length : text.indexOf(c))));
  return text.slice(0, cut).split('/').filter((s) => s.length > 0).map((s) => ({ text: s, dynamic: false }));
}

/** Route segments vs URL segments: ':param' takes one segment, '**' the rest; a dynamic URL segment only fits a parameter. */
function matches(route, url, prefix) {
  for (let i = 0; i < route.length; i++) {
    if (route[i] === '**') return true;
    if (i >= url.length) return false;
    if (route[i].startsWith(':')) continue;
    if (url[i].dynamic || url[i].text !== route[i]) return false;
  }
  return prefix || route.length === url.length;
}

function commandSegments(node, cx, result) {
  const commands = node.arguments[0];
  const extras = node.arguments[1];
  if (extras && ts.isObjectLiteralExpression(extras) && extras.properties.some((p) => p.name?.getText() === 'relativeTo')) result.resolution = 'Relative';
  if (!commands || !ts.isArrayLiteralExpression(commands)) {
    result.resolution = 'Dynamic';
    return null;
  }
  const segments = [];
  for (const e of commands.elements) {
    if (ts.isStringLiteral(e) || ts.isNoSubstitutionTemplateLiteral(e)) e.text.split('/').filter((s) => s.length > 0).forEach((s) => segments.push({ text: s, dynamic: false }));
    else if (ts.isNumericLiteral(e)) segments.push({ text: e.text, dynamic: false });
    else if (ts.isObjectLiteralExpression(e)) { result.resolution = 'Dynamic'; return null; } // matrix params / outlets
    else segments.push({ text: shorten(e.getText()), dynamic: true });
  }
  return segments;
}

function urlSegments(url) {
  if (!url) return null;
  let parts;
  if (ts.isStringLiteral(url) || ts.isNoSubstitutionTemplateLiteral(url)) parts = [{ text: url.text, dynamic: false }];
  else if (ts.isTemplateExpression(url)) {
    parts = [{ text: url.head.text, dynamic: false }];
    for (const span of url.templateSpans) parts.push({ text: shorten(span.expression.getText()), dynamic: true }, { text: span.literal.text, dynamic: false });
  } else return null;

  // Split literal parts on '/', drop query and fragment; a dynamic part stays one segment.
  const segments = [];
  let current = null;
  for (const part of parts) {
    if (part.dynamic) {
      current = current && !current.dynamic && current.text !== '' ? { text: `${current.text}{${part.text}}`, dynamic: true } : { text: part.text, dynamic: true };
      continue;
    }
    let text = part.text;
    const cut = Math.min(...['?', '#'].map((c) => (text.indexOf(c) < 0 ? text.length : text.indexOf(c))));
    const ended = cut < text.length;
    text = text.slice(0, cut);
    const pieces = text.split('/');
    pieces.forEach((piece, i) => {
      if (i > 0) { if (current && current.text !== '') segments.push(current); current = null; }
      if (piece !== '') current = current ? { text: current.text + piece, dynamic: current.dynamic } : { text: piece, dynamic: false };
    });
    if (ended) break;
  }
  if (current && current.text !== '') segments.push(current);
  return segments;
}

export const shorten = (text) => (text.length > 100 ? `${text.slice(0, 97)}...` : text).split('\n').map((l) => l.trim()).join(' ');
