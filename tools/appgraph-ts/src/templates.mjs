// Stage 7d: Angular templates, parsed with Angular's own compiler (@angular/compiler), never with regex.
//
// - usages: which components/directives each element is, decided like Angular does: CSS-selector matching
//   (SelectorMatcher) against the component's compilation scope (standalone imports, or its NgModule), with NgModules
//   expanded to their exports. Library metadata is read from the ɵcmp/ɵdir/ɵpipe/ɵmod declarations in their .d.ts files.
// - calls: template expressions calling the component's methods, e.g. (click)="submit()" or selected.emit(...).
// - pipes: resolved by name in the same scope.
// - routerLink: only where the RouterLink directive matches; relative links are resolved against the route that
//   renders the component (following the render tree), and matched to routes like router.navigate.
import fs from 'node:fs';
import path from 'node:path';
import ts from 'typescript';
import {
  ASTWithSource, BindingPipe, Call, CssSelector, DomElementSchemaRegistry, ImplicitReceiver, LiteralArray, LiteralPrimitive,
  PropertyRead, RecursiveAstVisitor, SafeCall, SafePropertyRead, SelectorMatcher, parseTemplate,
  TmplAstBoundAttribute, TmplAstBoundEvent, TmplAstBoundText, TmplAstDeferredBlock, TmplAstElement, TmplAstForLoopBlock,
  TmplAstIfBlock, TmplAstLetDeclaration, TmplAstSwitchBlock, TmplAstTemplate, TmplAstTextAttribute,
} from '@angular/compiler';
import { ordinal } from './discover.mjs';
import { routeFor, shorten, textSegments } from './relationships.mjs';
import { calleeOf, exportOf, location, resolve } from './symbols.mjs';

const ROUTER = '@angular/router';
const SCHEMA = new DomElementSchemaRegistry();
const ANGULAR_ELEMENTS = new Set(['ng-container', 'ng-content', 'ng-template']);

/**
 * @param {object} extracted extractSymbols() result
 * @param {object} relationships extractRelationships() result (routes; navigations are appended to)
 * @param {object[]} diagnostics shared list
 */
export function extractTemplates(extracted, relationships, diagnostics) {
  const { symbols, nodeIds, contexts } = extracted;
  const byId = new Map(symbols.map((s) => [s.id, s]));
  const nodeOf = new Map([...nodeIds].map(([node, id]) => [id, node]));
  const root = contexts.values().next().value?.root;
  const diag = (severity, code, message, project = null, loc = null) =>
    diagnostics.push({ severity, code, message: root ? message.split(root + path.sep).join('') : message, project, location: loc });
  const st = { byId, nodeOf, nodeIds, contexts, diag, incompleteScopes: 0, entryCache: new Map() };

  const templates = [];
  const usages = new Map();
  const calls = new Map();
  const pipes = new Map();
  const links = [];

  const components = symbols.filter((s) => s.angular?.kind === 'Component' && s.angular.template).sort((a, b) => ordinal(a.id, b.id));
  for (const component of components) {
    const cx = contexts.get(component.file);
    const t = component.angular.template;
    const source = templateSource(component, cx, st);
    // parsed: the template source was found and parsed (errors, if any, are FE140 and counted in errorCount).
    const entry = { component: component.id, path: t.path, inline: t.inline, startLine: t.inline ? t.startLine : null, parsed: source !== null, errorCount: 0 };
    templates.push(entry);
    if (source === null) continue;

    const scope = scopeOf(component, cx, st);
    const parsed = parseTemplate(source.text, t.path, { preserveWhitespaces: false });
    entry.errorCount = parsed.errors?.length ?? 0;
    const at = (span) => (span ? source.firstLine + span.start.line : source.firstLine);
    for (const error of parsed.errors ?? []) {
      diag('Warning', 'FE140', `Template of '${component.name}' does not parse: ${error.msg.split('\n')[0]}`, cx.project,
        { path: t.path, startLine: at(error.span), endLine: at(error.span) });
    }

    const walker = new TemplateWalker(component, scope, at, cx, st, { usages, calls, pipes, links });
    walker.walk(parsed.nodes);
  }

  if (st.incompleteScopes > 0)
    diag('Info', 'FE145', `${st.incompleteScopes} template scope(s) import something that cannot be resolved (no type information); unknown elements and pipes are not reported for them.`);

  const usageList = [...usages.values()].map((u) => ({ ...u, inputs: [...u.inputs.values()].sort((a, b) => ordinal(a.name, b.name)), outputs: [...u.outputs].sort(ordinal), lines: sortedLines(u.lines) }))
    .sort((a, b) => ordinal(a.component, b.component) || ordinal(refKey(a.target), refKey(b.target)) || ordinal(a.element, b.element));
  const callList = [...calls.values()].map((c) => ({ ...c, lines: sortedLines(c.lines) }))
    .sort((a, b) => ordinal(a.component, b.component) || ordinal(a.name, b.name) || ordinal(a.trigger, b.trigger));
  const pipeList = [...pipes.values()].map((p) => ({ ...p, lines: sortedLines(p.lines) }))
    .sort((a, b) => ordinal(a.component, b.component) || ordinal(a.name, b.name));

  const navigations = routerLinks(links, usageList, relationships.routes, st);
  relationships.navigations.push(...navigations);
  return { templates, templateUsages: usageList, templateCalls: callList, templatePipes: pipeList };
}

const sortedLines = (set) => [...set].sort((a, b) => a - b);
const refKey = (r) => `${r.symbolId ?? ''}|${r.module ?? ''}|${r.name}`;

// ====================================================================== template source

function templateSource(component, cx, st) {
  const t = component.angular.template;
  if (!t.inline) {
    const file = path.join(cx.root, t.path);
    if (!fs.existsSync(file)) return null; // FE121 already reported
    return { text: fs.readFileSync(file, 'utf8'), firstLine: 1 };
  }
  // Inline: the decorator's template string literal. Its first line is the line of the opening quote.
  const classNode = st.nodeOf.get(component.id);
  const literal = decoratorProperty(classNode, 'template', cx);
  if (!literal || !(ts.isStringLiteral(literal) || ts.isNoSubstitutionTemplateLiteral(literal))) return null; // FE123 already reported
  return { text: literal.text, firstLine: location(literal, cx).startLine };
}

function decoratorProperty(classNode, name, cx) {
  for (const d of ts.getDecorators(classNode) ?? []) {
    if (!ts.isCallExpression(d.expression)) continue;
    const kind = exportOf(calleeOf(d.expression), cx, '@angular/core')?.name;
    if (!['Component', 'Directive', 'NgModule'].includes(kind)) continue;
    const arg = d.expression.arguments[0];
    if (!arg || !ts.isObjectLiteralExpression(arg)) return null;
    const p = arg.properties.find((x) => ts.isPropertyAssignment(x) && x.name.getText() === name);
    return p ? p.initializer : null;
  }
  return null;
}

// ====================================================================== compilation scope

/**
 * The directives, components and pipes a component's template can use.
 * @returns {{ matcher: SelectorMatcher, pipes: Map<string, object>, complete: boolean, hasRouterLink: boolean }}
 */
function scopeOf(component, cx, st) {
  const entries = [];
  let complete = true;
  const classNode = st.nodeOf.get(component.id);

  const addDeclarations = (expression, ecx, as) => {
    const r = declarationsOf(expression, ecx, st);
    if (!r.complete) complete = false;
    for (const { declaration, dcx } of r.declarations) {
      const found = entriesOf(declaration, dcx, st, as);
      if (!found.complete) complete = false;
      entries.push(...found.entries);
    }
  };

  if (component.angular.standalone !== false) {
    const imports = decoratorProperty(classNode, 'imports', cx);
    if (imports) addDeclarations(imports, cx, 'import');
  } else {
    // Declared by an NgModule: its declarations, plus what its imports export.
    const modules = [...st.byId.values()].filter((s) => s.angular?.kind === 'NgModule' && s.angular.declarations.some((d) => d.symbolId === component.id));
    if (modules.length === 0) {
      st.diag('Warning', 'FE144', `'${component.name}' is not standalone but no NgModule of the workspace declares it; its template scope is unknown.`, cx.project, location(classNode, cx));
      complete = false;
    }
    for (const module of modules) {
      const mcx = st.contexts.get(module.file);
      const mnode = st.nodeOf.get(module.id);
      const declarations = decoratorProperty(mnode, 'declarations', mcx);
      if (declarations) addDeclarations(declarations, mcx, 'declaration');
      const imports = decoratorProperty(mnode, 'imports', mcx);
      if (imports) addDeclarations(imports, mcx, 'import');
    }
  }
  if (!complete) st.incompleteScopes++;

  const matcher = new SelectorMatcher();
  const pipes = new Map();
  const seen = new Set();
  for (const entry of entries) {
    const k = `${entry.kind}|${refKey(entry.ref)}`;
    if (seen.has(k)) continue;
    seen.add(k);
    if (entry.kind === 'Pipe') pipes.set(entry.name, entry);
    else if (entry.selector) matcher.addSelectables(CssSelector.parse(entry.selector), entry);
  }
  return { matcher, pipes, complete };
}

/** Declarations named by an imports/declarations/exports array (identifiers, forRoot() calls, forwardRef, spreads). */
function declarationsOf(expression, cx, st, seen = new Set()) {
  const result = { declarations: [], complete: true };
  const add = (e) => {
    if (ts.isSpreadElement(e)) e = e.expression;
    if (ts.isArrayLiteralExpression(e)) {
      e.elements.forEach(add);
      return;
    }
    if (ts.isCallExpression(e)) {
      const callee = e.expression;
      if (exportOf(callee, cx, '@angular/core')?.name === 'forwardRef' && e.arguments[0] && ts.isArrowFunction(e.arguments[0]) && !ts.isBlock(e.arguments[0].body)) return add(e.arguments[0].body);
      if (ts.isPropertyAccessExpression(callee)) return add(callee.expression); // RouterModule.forChild(...)
      result.complete = false;
      return;
    }
    const r = ts.isIdentifier(e) || ts.isPropertyAccessExpression(e) ? resolve(e, cx) : null;
    const d = r?.declaration;
    if (!d) {
      result.complete = false;
      return;
    }
    if (ts.isVariableDeclaration(d) && d.initializer && !seen.has(d)) { // const SHARED = [A, B]
      seen.add(d);
      const dcx = st.contexts.get(cx.rel(d.getSourceFile().fileName));
      if (dcx) {
        const inner = declarationsOf(d.initializer, dcx, st, seen);
        result.declarations.push(...inner.declarations);
        if (!inner.complete) result.complete = false;
        return;
      }
    }
    result.declarations.push({ declaration: d, dcx: cx });
  };
  add(expression);
  return result;
}

/** What one declaration contributes to a scope: itself (component/directive/pipe), or an NgModule's exports. */
function entriesOf(declaration, cx, st, as, depth = 0) {
  const cacheKey = declaration;
  if (st.entryCache.has(cacheKey)) return st.entryCache.get(cacheKey);
  const result = { entries: [], complete: true };
  st.entryCache.set(cacheKey, result); // cycles (modules re-exporting each other) stop here
  if (depth > 20) return result;

  const id = st.nodeIds.get(declaration);
  const symbol = id ? st.byId.get(id) : null;
  if (symbol) {
    const a = symbol.angular;
    if (!a) return result;
    if (a.kind === 'NgModule') {
      const mcx = st.contexts.get(symbol.file);
      const exports = decoratorProperty(st.nodeOf.get(symbol.id), 'exports', mcx);
      if (exports) {
        const r = declarationsOf(exports, mcx, st);
        if (!r.complete) result.complete = false;
        for (const x of r.declarations) {
          const inner = entriesOf(x.declaration, x.dcx, st, as, depth + 1);
          result.entries.push(...inner.entries);
          if (!inner.complete) result.complete = false;
        }
      }
    } else if (a.kind === 'Component' || a.kind === 'Directive') {
      const inputs = new Map();
      const outputs = new Map();
      for (const m of symbol.members) {
        if (m.decorators.includes('Input') || m.signal === 'input' || m.signal === 'input.required' || m.signal === 'model' || m.signal === 'model.required') inputs.set(m.name, m.id);
        if (m.decorators.includes('Output') || m.signal === 'output') outputs.set(m.name, m.id);
        if (m.signal === 'model' || m.signal === 'model.required') outputs.set(`${m.name}Change`, m.id);
      }
      result.entries.push({ kind: a.kind, selector: a.selector, ref: { name: symbol.name, symbolId: symbol.id, module: null, resolution: 'Solution', via: null }, inputs, outputs });
    } else if (a.kind === 'Pipe' && a.pipeName) {
      result.entries.push({ kind: 'Pipe', name: a.pipeName, ref: { name: symbol.name, symbolId: symbol.id, module: null, resolution: 'Solution', via: null } });
    }
    return result;
  }

  // A library class: read the metadata Angular compiles into its .d.ts (static ɵcmp / ɵdir / ɵpipe / ɵmod).
  if (!ts.isClassDeclaration(declaration)) return result;
  const module = packageOf(declaration);
  for (const member of declaration.members) {
    if (!ts.isPropertyDeclaration(member) || !member.type || !ts.isTypeReferenceNode(member.type)) continue;
    const name = member.name.getText();
    const args = member.type.typeArguments ?? [];
    const ref = { name: declaration.name?.text ?? 'default', symbolId: null, module, resolution: 'External', via: null };
    if ((name === 'ɵcmp' || name === 'ɵdir') && args.length >= 5) {
      result.entries.push({ kind: name === 'ɵcmp' ? 'Component' : 'Directive', selector: literalType(args[1]), ref, inputs: keyedAliases(args[3]), outputs: keyedAliases(args[4]) });
    } else if (name === 'ɵpipe' && args.length >= 2) {
      const pipeName = literalType(args[1]);
      if (pipeName) result.entries.push({ kind: 'Pipe', name: pipeName, ref });
    } else if (name === 'ɵmod' && args.length >= 4 && ts.isTupleTypeNode(args[3])) {
      for (const element of args[3].elements) {
        if (!ts.isTypeQueryNode(element)) continue;
        let symbol = cx.checker.getSymbolAtLocation(ts.isQualifiedName(element.exprName) ? element.exprName.right : element.exprName);
        if (symbol && symbol.flags & ts.SymbolFlags.Alias) symbol = cx.checker.getAliasedSymbol(symbol);
        const d = symbol?.declarations?.[0];
        if (!d) { result.complete = false; continue; }
        const inner = entriesOf(d, cx, st, as, depth + 1);
        result.entries.push(...inner.entries);
        if (!inner.complete) result.complete = false;
      }
    }
  }
  return result;
}

function literalType(node) {
  return node && ts.isLiteralTypeNode(node) && ts.isStringLiteral(node.literal) ? node.literal.text : null;
}

/** `{ "routerLink": { "alias": "routerLink"; ... } }` (inputs) or `{ "activateEvents": "activate" }` (outputs): public names. */
function keyedAliases(node) {
  const result = new Map();
  if (!node || !ts.isTypeLiteralNode(node)) return result;
  for (const m of node.members) {
    if (!ts.isPropertySignature(m) || !m.type) continue;
    let alias = literalType(m.type);
    if (!alias && ts.isTypeLiteralNode(m.type)) {
      const a = m.type.members.find((x) => ts.isPropertySignature(x) && propertyName(x.name) === 'alias');
      alias = a?.type ? literalType(a.type) : null;
    }
    result.set(alias ?? propertyName(m.name), null);
  }
  return result;
}

function packageOf(declaration) {
  const segments = path.resolve(declaration.getSourceFile().fileName).split(path.sep);
  const index = segments.lastIndexOf('node_modules');
  if (index < 0) return 'external';
  return segments[index + 1]?.startsWith('@') ? `${segments[index + 1]}/${segments[index + 2]}` : segments[index + 1];
}

// ====================================================================== walking a template

class TemplateWalker {
  constructor(component, scope, at, cx, st, out) {
    Object.assign(this, { component, scope, at, cx, st, out });
    this.members = new Map(component.members.map((m) => [m.name, m]));
    this.locals = [new Set()];
  }

  walk(nodes) {
    // #refs are visible everywhere in the template.
    const refs = new Set();
    const collect = (list) => list?.forEach((n) => {
      n.references?.forEach((r) => refs.add(r.name));
      collect(n.children);
    });
    collect(nodes);
    this.locals = [refs];
    this.nodes(nodes);
  }

  isLocal(name) {
    return this.locals.some((scope) => scope.has(name));
  }

  withLocals(names, fn) {
    this.locals.push(new Set(names));
    fn();
    this.locals.pop();
  }

  nodes(list) {
    for (const node of list ?? []) this.node(node);
  }

  node(n) {
    if (n instanceof TmplAstElement) {
      this.element(n, n.name, n.attributes, n.inputs, n.outputs);
      this.nodes(n.children);
    } else if (n instanceof TmplAstTemplate) {
      // <ng-template> or a *structural directive: directives match on its template attributes too.
      const textAttrs = [...n.attributes, ...n.templateAttrs.filter((a) => a instanceof TmplAstTextAttribute)];
      const boundAttrs = [...n.inputs, ...n.templateAttrs.filter((a) => a instanceof TmplAstBoundAttribute)];
      this.element(n, 'ng-template', textAttrs, boundAttrs, n.outputs);
      this.withLocals(n.variables.map((v) => v.name), () => this.nodes(n.children));
    } else if (n instanceof TmplAstBoundText) {
      this.expression(n.value, 'binding', n.sourceSpan);
    } else if (n instanceof TmplAstIfBlock) {
      for (const branch of n.branches) {
        if (branch.expression) this.expression(branch.expression, 'binding', branch.sourceSpan);
        this.withLocals(branch.expressionAlias ? [branch.expressionAlias.name] : [], () => this.nodes(branch.children));
      }
    } else if (n instanceof TmplAstForLoopBlock) {
      this.expression(n.expression, 'binding', n.sourceSpan);
      this.withLocals([n.item.name, ...n.contextVariables.map((v) => v.name)], () => {
        this.expression(n.trackBy, 'binding', n.sourceSpan);
        this.nodes(n.children);
      });
      if (n.empty) this.nodes(n.empty.children);
    } else if (n instanceof TmplAstSwitchBlock) {
      this.expression(n.expression, 'binding', n.sourceSpan);
      for (const c of n.cases) {
        if (c.expression) this.expression(c.expression, 'binding', c.sourceSpan);
        this.nodes(c.children);
      }
    } else if (n instanceof TmplAstDeferredBlock) {
      this.nodes(n.children);
      for (const part of [n.placeholder, n.loading, n.error]) if (part) this.nodes(part.children);
    } else if (n instanceof TmplAstLetDeclaration) {
      this.expression(n.value, 'binding', n.sourceSpan);
      this.locals[this.locals.length - 1].add(n.name);
    } else if (n?.children) {
      this.nodes(n.children);
    }
  }

  element(n, tagName, attributes, inputs, outputs) {
    const line = this.at(n.startSourceSpan ?? n.sourceSpan);

    // Directive matching, as Angular does it: element name, attributes, bound property names, event names.
    const selector = new CssSelector();
    selector.setElement(tagName);
    for (const a of attributes) {
      selector.addAttribute(a.name, a.value);
      if (a.name.toLowerCase() === 'class') words(a.value).forEach((c) => selector.addClassName(c));
    }
    for (const i of inputs) if (i.type === 0 || i.type === 5) selector.addAttribute(i.name, ''); // Property, TwoWay
    for (const o of outputs) if (o.type === 0 || o.type === 2) selector.addAttribute(o.name, ''); // Regular, TwoWay
    const matched = [];
    this.scope.matcher.match(selector, (_, entry) => { if (!matched.includes(entry)) matched.push(entry); });

    for (const entry of matched) {
      const k = `${this.component.id}|${refKey(entry.ref)}|${tagName}`;
      if (!this.out.usages.has(k))
        this.out.usages.set(k, { component: this.component.id, target: entry.ref, kind: entry.kind, element: tagName, inputs: new Map(), outputs: new Set(), lines: new Set() });
      const usage = this.out.usages.get(k);
      usage.lines.add(line);
      for (const i of inputs) if (entry.inputs.has(i.name)) usage.inputs.set(i.name, { name: i.name, memberId: entry.inputs.get(i.name) });
      for (const a of attributes) if (entry.inputs.has(a.name)) usage.inputs.set(a.name, { name: a.name, memberId: entry.inputs.get(a.name) });
      for (const o of outputs) if (entry.outputs.has(o.name)) usage.outputs.add(o.name);
    }

    // Known: standard HTML, Angular's own elements, or claimed by a component or by a directive's element selector
    // (e.g. RouterOutlet's "router-outlet").
    const claimed = matched.some((e) => e.kind === 'Component' || CssSelector.parse(e.selector).some((sel) => sel.element === tagName));
    const known = claimed || ANGULAR_ELEMENTS.has(tagName) || SCHEMA.hasElement(tagName, []);
    if (!known && this.scope.complete)
      this.st.diag('Warning', 'FE141', `'<${tagName}>' in the template of '${this.component.name}' is not a known element: no component in its scope matches it.`,
        this.cx.project, { path: this.component.angular.template.path, startLine: line, endLine: line });

    // routerLink: a link only where the RouterLink directive applies.
    const textLink = attributes.find((a) => a.name === 'routerLink');
    const boundLink = inputs.find((i) => i.name === 'routerLink');
    if (textLink || boundLink) {
      const isDirective = matched.some((e) => e.ref.name === 'RouterLink' && e.ref.module === ROUTER);
      if (isDirective) this.out.links.push({ component: this.component, text: textLink?.value ?? null, ast: boundLink?.value ?? null, line, cx: this.cx });
      else if (this.scope.complete)
        this.st.diag('Info', 'FE143', `routerLink in the template of '${this.component.name}' has no effect: RouterLink is not in its scope (it is only an attribute).`,
          this.cx.project, { path: this.component.angular.template.path, startLine: line, endLine: line });
    }

    for (const i of inputs) this.expression(i.value, 'binding', i.sourceSpan);
    for (const o of outputs) this.expression(o.handler, o.name, o.sourceSpan);
  }

  expression(ast, trigger, span) {
    if (!ast) return;
    const walker = this;
    const line = this.at(span);
    class Visitor extends RecursiveAstVisitor {
      visitCall(call, context) {
        walker.call(call, trigger, line);
        return super.visitCall(call, context);
      }

      visitSafeCall(call, context) {
        walker.call(call, trigger, line);
        return super.visitSafeCall(call, context);
      }

      visitPipe(pipe, context) {
        walker.pipe(pipe, line);
        return super.visitPipe(pipe, context);
      }
    }
    (ast instanceof ASTWithSource ? ast.ast : ast).visit(new Visitor(), null);
  }

  /** `submit()` → the component's method; `selected.emit(x)` → a call through the `selected` member. */
  call(call, trigger, line) {
    const receiver = call.receiver;
    const isRead = (r) => r instanceof PropertyRead || r instanceof SafePropertyRead;
    if (!isRead(receiver)) return;
    let name = null;
    let member = null;
    if (receiver.receiver instanceof ImplicitReceiver) {
      if (this.isLocal(receiver.name)) return;
      member = this.members.get(receiver.name);
      if (member && member.kind !== 'Method') return; // a signal or function-valued property read, not a method call
      name = receiver.name;
    } else if (isRead(receiver.receiver) && receiver.receiver.receiver instanceof ImplicitReceiver) {
      if (this.isLocal(receiver.receiver.name)) return;
      member = this.members.get(receiver.receiver.name);
      name = `${receiver.receiver.name}.${receiver.name}`;
    } else {
      return;
    }
    const k = `${this.component.id}|${name}|${trigger}`;
    if (!this.out.calls.has(k)) this.out.calls.set(k, { component: this.component.id, name, memberId: member?.id ?? null, trigger, lines: new Set() });
    this.out.calls.get(k).lines.add(line);
  }

  pipe(pipe, line) {
    const entry = this.scope.pipes.get(pipe.name);
    if (!entry && this.scope.complete)
      this.st.diag('Warning', 'FE142', `Pipe '${pipe.name}' in the template of '${this.component.name}' is not in its scope.`,
        this.cx.project, { path: this.component.angular.template.path, startLine: line, endLine: line });
    const k = `${this.component.id}|${pipe.name}`;
    if (!this.out.pipes.has(k)) this.out.pipes.set(k, { component: this.component.id, name: pipe.name, pipe: entry?.ref ?? null, lines: new Set() });
    this.out.pipes.get(k).lines.add(line);
  }
}

// ====================================================================== routerLink

/**
 * routerLink is relative to the route that renders the component. A routed component's route is the one that shows it;
 * a child component inherits the routes of the components that render it (through template usages).
 */
function routerLinks(links, usages, routes, st) {
  const result = [];
  const renderedBy = new Map(); // child component id -> parent component ids
  for (const u of usages) {
    if (u.kind !== 'Component' || !u.target.symbolId) continue;
    if (!renderedBy.has(u.target.symbolId)) renderedBy.set(u.target.symbolId, new Set());
    renderedBy.get(u.target.symbolId).add(u.component);
  }
  const basesOf = (componentId, seen = new Set()) => {
    if (seen.has(componentId)) return new Set();
    seen.add(componentId);
    const bases = new Set(routes.filter((r) => r.mounted && r.fullPath !== null
      && (r.component?.symbolId === componentId || r.loadComponent?.symbolId === componentId)).map((r) => r.fullPath));
    if (bases.size === 0)
      for (const parent of renderedBy.get(componentId) ?? []) basesOf(parent, seen).forEach((b) => bases.add(b));
    return bases;
  };

  for (const link of links) {
    const { component, cx, line } = link;
    const nav = { from: component.id, method: 'routerLink', pattern: null, routeId: null, resolution: 'Dynamic', line };
    const loc = { path: component.angular.template.path, startLine: line, endLine: line };
    const target = linkSegments(link);
    if (target === null) {
      st.diag('Info', 'FE134', `routerLink in the template of '${component.name}': the target is not statically known.`, cx.project, loc);
      result.push(nav);
      continue;
    }
    let segments = target.segments;
    if (!target.absolute) {
      const bases = [...basesOf(component.id)];
      if (bases.length !== 1) {
        nav.resolution = 'Relative';
        nav.pattern = segments.map((s) => (s.dynamic ? `{${s.text}}` : s.text)).join('/');
        st.diag('Info', 'FE134', `routerLink '${nav.pattern}' in the template of '${component.name}' is relative, and the component is rendered under ${bases.length === 0 ? 'no route' : `${bases.length} routes`}; the route it reaches is not resolved.`, cx.project, loc);
        result.push(nav);
        continue;
      }
      segments = [...textSegments(bases[0]), ...segments];
    }
    nav.pattern = '/' + segments.map((s) => (s.dynamic ? `{${s.text}}` : s.text)).join('/');
    Object.assign(nav, routeFor(segments, routes));
    if (nav.resolution === 'Unmatched')
      st.diag('Warning', 'FE135', `routerLink to '${nav.pattern}' in the template of '${component.name}' matches no route.`, cx.project, loc);
    result.push(nav);
  }
  return result;
}

/** routerLink="/a/b", [routerLink]="'/a'" or [routerLink]="['/a', id]": { absolute, segments }, or null when dynamic. */
function linkSegments(link) {
  if (link.text !== null) return { absolute: link.text.startsWith('/'), segments: textSegments(link.text) };
  const source = link.ast instanceof ASTWithSource ? link.ast.source ?? '' : '';
  const ast = link.ast instanceof ASTWithSource ? link.ast.ast : link.ast;
  if (ast instanceof LiteralPrimitive && typeof ast.value === 'string') return { absolute: ast.value.startsWith('/'), segments: textSegments(ast.value) };
  if (!(ast instanceof LiteralArray) || ast.expressions.length === 0) return null;
  const segments = [];
  let absolute = false;
  ast.expressions.forEach((e, i) => {
    if (e instanceof LiteralPrimitive && (typeof e.value === 'string' || typeof e.value === 'number')) {
      const text = String(e.value);
      if (i === 0) absolute = text.startsWith('/');
      segments.push(...textSegments(text));
    } else {
      segments.push({ text: shorten(source.slice(e.span.start, e.span.end)), dynamic: true });
    }
  });
  return { absolute, segments };
}

/** `"alias"` or `alias` as a property name in a .d.ts type literal. */
function propertyName(name) {
  return ts.isStringLiteral(name) || ts.isIdentifier(name) ? name.text : name.getText();
}

/** Whitespace-separated words (a class attribute value). */
function words(text) {
  const result = [];
  let current = '';
  for (const ch of text) {
    if (ch === ' ' || ch === '\t' || ch === '\n' || ch === '\r' || ch === '\f') {
      if (current) result.push(current);
      current = '';
    } else current += ch;
  }
  if (current) result.push(current);
  return result;
}
