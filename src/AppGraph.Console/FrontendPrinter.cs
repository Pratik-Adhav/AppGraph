using AppGraph.Core.Frontend;

namespace AppGraph.ConsoleHost;

internal static class FrontendPrinter
{
    private static string Short(string id) => id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;

    private static string Ref(SymbolReference r)
        => r.Resolution is ReferenceResolution.Solution or ReferenceResolution.Local && r.SymbolId is not null ? Short(r.SymbolId) : $"{r.Name} ({r.Module ?? r.Resolution.ToString()})";

    public static void Print(FrontendInventory f, TextWriter output)
    {
        var v = f.Versions;
        output.WriteLine($"Workspace: {f.WorkspacePath} ({f.Framework}, id '{f.WorkspaceId}')");
        output.WriteLine($"Angular: declared {v.AngularDeclared ?? "?"}, installed {v.AngularInstalled ?? "not installed"}; " +
                         $"TypeScript: declared {v.TypeScriptDeclared ?? "?"}, installed {v.TypeScriptInstalled ?? "not installed"}");
        if (f.Tool is { } t)
            output.WriteLine($"Analyzer: {t.Name} {t.Version} (TypeScript {t.TypeScript}, contract v{t.ContractVersion})");

        output.WriteLine();
        TextTable.Write(output, ["Project", "Type", "Builder", "tsconfig", "Configurations", "Default", "Sources"],
            f.Projects.Select(p => new[]
            {
                p.Name, p.ProjectType ?? "?", p.Builder ?? "(no build)", p.TsConfig ?? "",
                string.Join(", ", p.Configurations.Select(c => c.FileReplacements.Count == 0 ? c.Name : $"{c.Name} ({c.FileReplacements.Count} replacement(s))")),
                p.DefaultConfiguration ?? "", p.SourceFiles.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }).ToList());

        output.WriteLine();
        output.WriteLine($"Files: {f.Files.Count}; symbols: {f.Symbols.Count} (" +
                         string.Join(", ", f.Symbols.GroupBy(s => s.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")) + ")");
        var angular = f.Symbols.Where(s => s.Angular is not null).ToList();
        output.WriteLine($"Angular: " + string.Join(", ", angular.GroupBy(s => s.Angular!.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));
        output.WriteLine();
        TextTable.Write(output, ["Angular class", "Kind", "Selector / name", "Standalone", "Template", "Imports / providers", "File"],
            angular.Select(s =>
            {
                var a = s.Angular!;
                var standalone = a.Standalone is null ? "?" : $"{(a.Standalone.Value ? "yes" : "no")}{(a.StandaloneSource == StandaloneSource.Default ? " (default)" : "")}";
                var template = a.Template is null ? "" : a.Template.Inline ? $"inline:{a.Template.StartLine}" : a.Template.Path;
                var refs = a.Imports.Concat(a.Providers).Concat(a.Declarations).Select(r => r.Name + (r.Via is null ? "" : $" ({r.Via})"));
                var name = a.Kind == AngularKind.Pipe ? a.PipeName : a.Kind == AngularKind.Injectable ? a.ProvidedIn is null ? "" : $"providedIn {a.ProvidedIn}" : a.Selector;
                return new[]
                {
                    s.Name, a.Kind + (a.Confidence == DetectionConfidence.Medium ? " (medium)" : ""), name ?? "",
                    a.Kind is AngularKind.Component or AngularKind.Directive or AngularKind.Pipe ? standalone : "",
                    template, string.Join(", ", refs), s.File,
                };
            }).ToList());

        output.WriteLine();
        foreach (var b in f.Bootstrap)
            output.WriteLine($"Bootstrap ({b.Kind}) at {b.File}:{b.Line}: {Ref(b.Root)}{(b.Config is null ? "" : $" with {Ref(b.Config)}")}");

        output.WriteLine();
        output.WriteLine($"Routes: {f.Routes.Count}");
        TextTable.Write(output, ["Route", "Shows", "Guards", "Defined at"],
            f.Routes.Select(r => new[]
            {
                r.FullPath ?? $"{r.Path} (not mounted)",
                r.RedirectTo is not null ? $"redirect -> {r.RedirectFullPath ?? r.RedirectTo}"
                    : r.Component is not null ? Ref(r.Component)
                    : r.LoadComponent is not null ? $"lazy {Ref(r.LoadComponent)}"
                    : r.LoadChildren is not null ? $"lazy children {Ref(r.LoadChildren)}" : "(children only)",
                string.Join(", ", r.Guards.Select(g => $"{g.Kind} {Ref(g.Ref)}")),
                $"{r.DefinedIn.Path}:{r.DefinedIn.StartLine}",
            }).ToList());

        output.WriteLine();
        output.WriteLine($"Templates: {f.Templates.Count} ({f.Templates.Count(t => t.Inline)} inline, {f.Templates.Sum(t => t.ErrorCount)} parse error(s))");
        TextTable.Write(output, ["Template of", "Uses", "Calls", "Pipes"],
            f.Templates.Select(t => new[]
            {
                Short(t.Component),
                string.Join(", ", f.TemplateUsages.Where(u => u.Component == t.Component).Select(u => Ref(u.Target))),
                string.Join(", ", f.TemplateCalls.Where(c => c.Component == t.Component).Select(c => $"{c.Name} ({c.Trigger})")),
                string.Join(", ", f.TemplatePipes.Where(p => p.Component == t.Component).Select(p => p.Name)),
            }).ToList());

        output.WriteLine();
        output.WriteLine($"Navigations: {f.Navigations.Count}");
        foreach (var n in f.Navigations)
            output.WriteLine($"  {Short(n.From)} {n.Method} {n.Pattern ?? "(dynamic)"} -> {n.RouteId ?? "-"} [{n.Resolution}]");

        output.WriteLine();
        output.WriteLine($"Injections: {f.Injections.Count}");
        foreach (var i in f.Injections)
            output.WriteLine($"  {Short(i.Symbol)} <- {Ref(i.Token)} ({i.Kind}{(i.Optional ? ", optional" : "")})");

        var bySolution = f.Calls.GroupBy(c => c.Target.Resolution).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
        output.WriteLine();
        output.WriteLine($"Calls (caller -> target pairs): {f.Calls.Count} ({string.Join(", ", bySolution)})");
        foreach (var c in f.Calls.Where(c => c.Target.Resolution == ReferenceResolution.Solution))
            output.WriteLine($"  {Short(c.From)} -> {Short(c.Target.SymbolId!)}");

        output.WriteLine();
        output.WriteLine($"Diagnostics: {f.Diagnostics.Count}");
        foreach (var d in f.Diagnostics)
        {
            var where = d.Location is null ? "" : $" at {d.Location.Path}:{d.Location.StartLine}";
            var project = d.ProjectId is null ? "" : $" [{d.ProjectId}]";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{project}{where}: {d.Message}");
        }
    }
}
