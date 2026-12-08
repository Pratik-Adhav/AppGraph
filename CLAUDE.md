# AppGraph

AppGraph is a console application that analyzes an Angular frontend, a .NET solution and a SQL Server database and builds one knowledge graph of the application (frontend → backend → database: routes, components, projects, types, methods, APIs, DB objects, and the relationships between them). The graph is the product. Accuracy is the top priority; UX is not. Output must also serve AI coding agents: strong context for minimal tokens.

## Scope (V1)
- C# / .NET 6+ / ASP.NET Core Web API solutions (SDK-style projects only)
- SQL Server
- Angular frontends (TypeScript), Angular only for now; keep the frontend model framework-neutral (see docs/frontend-plan.md)
- No AI, no UI, no cloud, no auth, no Neo4j

## Hard rules
- Roslyn (Microsoft.CodeAnalysis) is the source of truth for code. Never use regex or string matching to analyze C#.
- Use Microsoft.SqlServer.TransactSql.ScriptDom to parse T-SQL. Never regex SQL.
- The TypeScript compiler API (type checker) is the source of truth for TypeScript/JavaScript, and @angular/compiler's parser for Angular templates. They run in the Node tool tools/appgraph-ts. Never regex TS, JS or HTML templates.
- Domain model classes in AppGraph.Core must NOT reference Roslyn, MSBuild, SQL client, or Node/TypeScript types.
- Every node has a stable, deterministic ID: two scans of unchanged input must produce identical IDs.
- Never silently swallow load/parse failures. Collect them as diagnostics and include them in output.
- Configuration (solution path, connection string, frontend path, build configuration, output) comes from appgraph.json, overridable by command-line options. Never store the database password in a file: it comes from an environment variable (default APPGRAPH_SQL_PASSWORD).

## Solution layout
- AppGraph.Core: domain model (nodes, edges, inventories), no external analysis deps
- AppGraph.Discovery: Layer 1, solution/project discovery
- AppGraph.CodeAnalysis: Layer 2, Roslyn analysis
- AppGraph.DbAnalysis: Layer 3, SQL Server analysis
- AppGraph.FrontendAnalysis: Layer 7 (frontend), runs tools/appgraph-ts and maps its versioned JSON contract
- tools/appgraph-ts: Node tool (TypeScript compiler API, Angular compiler), pinned versions
- AppGraph.Graph: Layer 4, graph builder + SQLite persistence
- AppGraph.Query: Layer 5, query engine
- AppGraph.Reports: report generation
- AppGraph.Console: host (commands scan, doctor, init, query, report; launched by ./appgraph)
- tests/AppGraph.Tests: xUnit
- fixtures/: hand-made sample solutions + SQL scripts with known expected results

## Working style
- Implement only the stage requested. Do not start later stages.
- Before coding, briefly state your plan and any design decisions. After coding, explain the key decisions and anything uncertain, so I can learn and review.
- Every stage ends with tests against the fixtures with exact expected values.
