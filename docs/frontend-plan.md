# Frontend (Angular) plan: Stage 7

Goal: one connected map **frontend → backend → database**:

`Client route → Component → Angular service → HTTP call → Endpoint → Controller → Service → Repository → Procedure → Table`

…with output optimized for AI coding agents (strong context, minimal tokens).

## Decisions
- **Angular only** for now. The frontend domain model stays framework-neutral (a `framework` property) so a React
  adapter can be added later without a rewrite.
- **TypeScript compiler API** (type checker) is the source of truth for `.ts`; **`@angular/compiler`'s template parser**
  for templates. Never regex.
- Both run in a small **Node tool** (`tools/appgraph-ts`, plain ES modules, pinned versions: TypeScript 5.9.3,
  Angular compiler 21.0.0). `AppGraph.FrontendAnalysis` runs it and validates a **versioned JSON contract**. Core
  holds only plain records (no Node/TS types).
- Requires **Node 18+**, and `npm ci` once in `tools/appgraph-ts`. Analyzed apps need `npm install` (their
  `node_modules` is read for type information, never executed). Missing pieces are diagnostics, never silent skips.
- **Build configurations:** every configuration is resolved (`fileReplacements`); HTTP calls are linked using the
  configuration set by `"frontendConfiguration"` in appgraph.json or `--configuration` (default `development`), and differences are reported.
- **HTTP:** `HttpClient` calls are linked; `fetch` calls are detected and reported as not linked.

## Stages (each ends with exact-value tests against `fixtures/SampleShop/ui`)
| Stage | Scope |
|---|---|
| 7a Foundation (done) | CLAUDE.md scope, Node tool + .NET bridge, workspace discovery (angular.json projects, tsconfig incl. `extends`, source files, build configurations, `fileReplacements`, versions), Core model, fixtures |
| 7b Symbols (done) | Components, directives, pipes, injectables, NgModules, classes/methods; selectors, templates, standalone imports; stable IDs |
| 7c TS relationships (done) | Constructor/`inject()` injection, method calls (type checker), routes (Routes, provideRouter, RouterModule, children, redirects, guards, lazy loadComponent/loadChildren), `router.navigate*` |
| 7d Templates (done) | Child components by selector (import scope), event/property bindings → methods, pipes, `routerLink` → routes, control flow / `@defer` |
| 7e HTTP linking (done) | HttpClient detection, cross-file URL constant folding, environment per configuration, ASP.NET-route matching (case-insensitive, literal-before-parameter precedence, constraints), High/Medium confidence, unresolved/unmatched → diagnostics |
| 7f Graph (done) | Node types ClientRoute, Component, Directive, Pipe, AngularService, NgModule; edges ROUTES_TO, INJECTS, RENDERS, NAVIGATES, CALLS_API; schema v2 |
| 7g Queries + reports (done) | Paths from route/component to tables, impact reaching screens, `screens`, `api-calls`, `unused-endpoints`; Frontend report; API report "called by frontend" |
| 7h Agent context (done) | Token-optimized context pack for AI coding agents (index + per-feature chains, short aliases, deduplicated, one fact per line); measured token budget |
| 7i Manual run (done) | OnlineCourse.API + OnlineCourseDB + online-course-ui scanned together and reviewed. Fixed from it: NuGet audit warnings no longer fail a loaded project (DISC034), EF configuration calls no longer make a class a Repository, EF navigations in Select/Where/... and queries continued through locals read the joined tables, context-pack chains merged per table. Ease of use: appgraph.json + options, password from the environment, `./appgraph` launcher, `doctor`, `init`, a quiet console with grouped diagnostics |

## Known limits (reported, not hidden)
Run-time built URLs, URL-rewriting interceptors, non-HttpClient clients (fetch: detected only, axios: not), dynamic
components/routes, deployment-time configuration.
