<!--
AppGraph instructions for CLAUDE CODE: TEMPLATE (GitHub Copilot: see copilot-instructions.md next to this file).
Copy everything below this comment into CLAUDE.md in the folder you start Claude Code in, or in a parent folder of the
app's repositories (Claude Code also reads CLAUDE.md in parent folders; don't place it above the app, or every project
below that folder loads it). Other agents: AGENTS.md, or the file your agent reads.
Then replace the placeholders:
  <APP>       the application's name
  <UI>        absolute path of the Angular workspace (folder with angular.json)
  <API>       absolute path of the .NET solution folder
  <DB>        the database name
  <APPGRAPH>  absolute path of the AppGraph folder
Keep it short: the agent loads this text in every session.
-->
# <APP>: working with the AppGraph map

Angular UI: <UI> | .NET API: <API> | database: SQL Server <DB>
App map: `<APPGRAPH>/out/<run>/context/`, where `<run>` is the folder name in `<APPGRAPH>/out/latest-run.txt`.

## The rule
The map tells you **where to look**; the code tells you **what is true**. Use the map first to find the right files and
flows instead of searching. Confirm everything you state or change in the code itself. The code is the final source of truth.

## Workflow
1. **Orient:** `cat <APPGRAPH>/out/latest-run.txt`, then read `context/index.md` of that run (legend, features, scan date,
   HTTP calls that are not linked, diagnostics).
2. **Narrow:** read only the `features/<name>.md` files the task touches. Read each one whole: they are never cut.
3. **Go to the code:** open the files at the `locations:` lines (`ui:` paths are relative to the UI folder, the others to
   the API folder). Read the whole method or component and what you need around it: the map gives the place, not the
   details (conditions, mappings, DTO fields, null handling, error paths).
4. **Fill the gaps** by searching only where the map is silent (see "What the map does not see").
5. **Impact and call questions:** run `cd <APPGRAPH> && ./appgraph query impact|callers|paths|screens|api-calls <name>`
   instead of opening many files, then read the code of the results you rely on.

## Verify before you conclude
- Every file:line, method, column or behaviour in your answer comes from code you read in this session, not from the map alone.
- Never change code based only on the map: read the code you change and its direct callers first.
- Possibilities are marked and need checking: `~>` (through an interface or DI: a possible target), `=>?` (HTTP link with
  medium confidence), and query flags such as ViaInterface or ViaDiBinding.
- If the map and the code disagree (a file, method, route or line moved or missing), trust the code, say once
  "the AppGraph map looks outdated (scan <date>)", and use normal search for that part. Never run `./appgraph scan`:
  the user runs it.
- After changing code, build and test as you normally would. The map is not a test.

## What the map does not see
Calls through reflection, `dynamic` or delegates; services created by factories; URLs built at run time and HTTP
interceptors; SQL built from strings, and dynamic SQL inside procedures; configuration (appsettings, environment files
other than API base URLs), middleware, authorization policies, styles. `index.md` lists the gaps it found. For these, read the code.

## Token discipline
- Don't read AppGraph's `reports/`, `*.json` or `appgraph.db`: they are large and meant for people and tools.
- Read the cited code range rather than whole large files when a method is enough; don't re-read files already in
  context; don't run broad searches when the map names the place.
- Skip the map when the task already names the file or includes a stack trace, and for tasks that are not about the app's code.
- Saving tokens never justifies guessing: when unsure, read more code.
