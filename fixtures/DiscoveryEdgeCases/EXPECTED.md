# DiscoveryEdgeCases — Expected Inventory

Ground truth for the Layer 1 paths that SampleShop does not exercise. Asserted by
`tests/AppGraph.Tests/Discovery/EdgeCaseInventoryTests.cs`.

**This fixture must never be restored or built.** Several expectations depend on it being
unrestored (DISC025, and UnitTests being classified as Test via its package reference). Several
projects are broken on purpose. A test guards that no `project.assets.json` exists here.

IDs are relative to this folder. `EdgeCases.sln` is written by hand because `dotnet sln add`
refuses missing or malformed entries.

## Skipped entries (one solution-level diagnostic each, nothing else at solution level)

| ID                                    | Reason                 | Code    | Severity |
|---------------------------------------|------------------------|---------|----------|
| `db/ShopDb/ShopDb.sqlproj`            | SqlProject             | DISC013 | Warning  |
| `legacy/LegacyLib/LegacyLib.csproj`   | LegacyNonSdkProject    | DISC011 | Warning  |
| `missing/Ghost/Ghost.csproj`          | FileNotFound           | DISC010 | Error    |
| `shared/SharedCode/SharedCode.shproj` | SharedProject          | DISC012 | Warning  |
| `src/Broken/Broken.csproj`            | InvalidProjectFile     | DISC016 | Error    |
| `src/VbLib/VbLib.vbproj`              | UnsupportedProjectType | DISC014 | Warning  |

The solution folder `src` is not a project and does not appear anywhere.

## Analyzable projects

| ID                                       | Kind         | TFMs            | Docs   | What it exercises |
|------------------------------------------|--------------|-----------------|--------|-------------------|
| `src/BadSdk/BadSdk.csproj`               | Unknown      | (none)          | null   | `Sdk="Contoso.Missing.Sdk"`: evaluation fails (DISC020 with MSB4236), DISC026, not loaded into the workspace (DISC032, Info) |
| `src/ConsoleApp/ConsoleApp.csproj`       | Console      | net9.0          | 1      | Reference validation (below) |
| `src/CpmLib/CpmLib.csproj`               | ClassLibrary | net9.0          | 0      | Central Package Management via its own `Directory.Packages.props` |
| `src/DesktopApp/DesktopApp.csproj`       | Unknown      | net9.0          | 0      | `OutputType=WinExe`, reason "OutputType=WinExe (desktop application) is not a V1 kind" |
| `src/Lib/Lib.csproj`                     | ClassLibrary | net9.0          | 1      | Plain library |
| `src/MultiLib/MultiLib.csproj`           | ClassLibrary | net8.0; net9.0  | 1      | TFM-conditional items, one entry for two TFMs |
| `src/SdkElementLib/SdkElementLib.csproj` | ClassLibrary | net9.0          | 0      | `<Sdk Name="..."/>` spelling counts as SDK-style |
| `src/SdkImportLib/SdkImportLib.csproj`   | ClassLibrary | net9.0          | 0      | `<Import Sdk="..."/>` spelling counts as SDK-style |
| `src/UnitTests/UnitTests.csproj`         | Test         | net9.0          | 0      | No `IsTestProject`: Test via the Microsoft.NET.Test.Sdk reference |

Every project whose evaluation succeeds also gets DISC025 (not restored).

## ConsoleApp project references

| Referenced ID                            | TFMs   | Diagnostic |
|------------------------------------------|--------|------------|
| `legacy/LegacyLib/LegacyLib.csproj`      | net9.0 | none (in the solution, skipped as legacy) |
| `src/Lib/Lib.csproj`                     | net9.0 | none |
| `src/Missing/Missing.csproj`             | net9.0 | DISC023 (file does not exist) |
| `src/NotInSolution/NotInSolution.csproj` | net9.0 | DISC024 (exists, not in solution) |

The design-time build of ConsoleApp also fails because of these references. Those MSBuildWorkspace
diagnostics (DISC030/DISC031) are attributed to ConsoleApp. Their exact wording and count depend on
the machine (e.g. whether Mono is installed), so tests only assert that a DISC030 is present.

## MultiLib

- Project references: `src/Lib/Lib.csproj` for **net9.0 only** (conditional ItemGroup).
- Packages:

| Package          | Version | TFMs           |
|------------------|---------|----------------|
| Humanizer.Core   | (none)  | net8.0; net9.0 |
| Newtonsoft.Json  | 13.0.3  | net8.0; net9.0 |
| System.Text.Json | 8.0.5   | net8.0         |

- Diagnostics (excluding workspace): DISC022 ×2 (Humanizer.Core, once per TFM), DISC025.

## CpmLib packages

| Package | Version | Why |
|---------|---------|-----|
| Dapper  | 2.1.66  | from `PackageVersion` in Directory.Packages.props |
| Polly   | (none)  | no `PackageVersion` and no `VersionOverride`: DISC022 |
| Serilog | 3.1.1   | `VersionOverride="3.1.1"` beats the central 4.0.0 |
