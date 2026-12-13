using System.Text;
using AppGraph.Query;

namespace AppGraph.Reports;

/// <summary>Renders report models as GitHub-flavored Markdown. Pure function of the model: same model, same text.</summary>
public static class MarkdownRenderer
{
    public static string Render(SolutionSummaryReport r)
    {
        var md = new Md();
        md.Title("Solution Summary", r.Header);

        md.H2("Totals");
        md.Table(["Item", "Count"], r.Totals.Select(c => new[] { c.Name.StartsWith("  ", StringComparison.Ordinal) ? "· " + c.Name.Trim() : c.Name, N(c.Value) }));

        md.H2($"Projects ({r.Projects.Count})");
        md.Table(["Project", "Kind", "Target frameworks", "Documents", "Namespaces", "Classes", "Interfaces", "Members", "Skipped"],
            r.Projects.Select(p => new[] { p.Name, p.Kind ?? "", J(p.TargetFrameworks), N(p.SourceDocuments), N(p.Namespaces), N(p.Classes), N(p.Interfaces), N(p.Methods), p.Skipped ?? "" }));

        md.H2($"Classes ({r.Classes.Count})");
        md.Line("Every non-interface type: classes, records, structs and enums (see Kind).");
        md.Table(["Type", "Kind", "Role", "Namespace", "Project", "Access", "Modifiers", "Members", "Location"],
            r.Classes.Select(t => new[] { t.Name, t.Kind, t.Role ?? "", t.Namespace, t.Project, t.Accessibility, J(t.Modifiers), N(t.Members), t.Location ?? "" }));

        md.H2($"Interfaces ({r.Interfaces.Count})");
        md.Table(["Interface", "Role", "Namespace", "Project", "Access", "Members", "Location"],
            r.Interfaces.Select(t => new[] { t.Name, t.Role ?? "", t.Namespace, t.Project, t.Accessibility, N(t.Members), t.Location ?? "" }));

        md.H2($"Methods ({r.Methods.Count})");
        md.Line("All members: methods, constructors, properties, local functions, and compiler-synthesized call targets.");
        foreach (var group in r.Methods.GroupBy(m => m.Type))
        {
            md.H3($"{(group.Key.Length == 0 ? "(no containing type)" : group.Key)} ({group.Count()})");
            md.Table(["Member", "Kind", "Access", "Modifiers", "Location"],
                group.Select(m => new[] { m.Signature, m.Kind, m.Accessibility ?? "", J(m.Modifiers), m.Location ?? "" }));
        }

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    public static string Render(DependencyReport r)
    {
        var md = new Md();
        md.Title("Dependency Report", r.Header);

        md.H2($"Project dependencies ({r.ProjectDependencies.Count})");
        md.Table(["From", "To", "Target frameworks"], r.ProjectDependencies.Select(d => new[] { d.From, d.To, J(d.TargetFrameworks) }));

        md.H2($"Package references ({r.Packages.Count})");
        md.Table(["Project", "Package", "Version"], r.Packages.Select(p => new[] { p.Project, p.Package, p.Version ?? "" }));

        md.H2($"Class dependencies ({r.TypeDependencies.Count})");
        md.Line("Dependencies between solution types. External types (framework, packages) are not listed.");
        md.Table(["From", "Kind", "To", "Usage"], r.TypeDependencies.Select(d => new[] { d.From, d.Kind, d.To, J(d.Usage) }));

        md.H3("Coupling");
        md.Line("Depends on = distinct solution types this type uses, inherits or implements; depended on by = the reverse.");
        md.Table(["Type", "Role", "Depends on", "Depended on by"], r.TypeCoupling.Select(c => new[] { c.Type, c.Role, N(c.DependsOn), N(c.DependedOnBy) }));

        md.H3($"DI bindings ({r.DiBindings.Count})");
        md.Table(["Service", "Implementation", "Lifetime", "Registered at"], r.DiBindings.Select(b => new[] { b.Service, b.Implementation, b.Lifetime, b.Location ?? "" }));

        md.H2($"Method dependencies ({r.MethodDependencies.Count})");
        md.Line("Calls between solution members. Possible targets: implementations/overrides the call may dispatch to, narrowed by receiver type.");
        md.Table(["Caller", "Kind", "Callee", "Receiver", "Sites", "Possible targets"],
            r.MethodDependencies.Select(d => new[] { d.Caller, d.Kind, d.Callee, d.Receiver ?? "", N(d.Sites), J(d.PossibleTargets) }));

        md.H2($"Cycles ({r.Cycles.Count})");
        if (r.Cycles.Count == 0)
            md.Line("None.");
        else
            md.Table(["Level", "Members"], r.Cycles.Select(c => new[] { c.Level, string.Join(" <-> ", c.Members) }));

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    public static string Render(ApiReport r)
    {
        var md = new Md();
        md.Title("API Report", r.Header);

        md.H2($"Controllers ({r.Controllers.Count})");
        md.Table(["Controller", "Project", "[ApiController]", "Routes", "Endpoints", "Services used", "Classified by"],
            r.Controllers.Select(c => new[] { c.Name, c.Project, c.IsApiController ? "yes" : "no", J(c.RouteTemplates), J(c.Endpoints), J(c.ServicesUsed), c.RoleEvidence }));

        md.H2($"Endpoints ({r.Endpoints.Count})");
        md.Line("Services, repositories and tables are reached through the handler's calls (transitively, through interface dispatch).");
        // "Called by frontend" only when the scan analyzed a frontend.
        var withFrontend = r.Endpoints.Any(e => e.CalledByFrontend is not null);
        md.Table(withFrontend
                ? ["Method", "Route", "Source", "Handler", "Owner", "Services", "Repositories", "Tables", "Called by frontend"]
                : ["Method", "Route", "Source", "Handler", "Owner", "Services", "Repositories", "Tables"],
            r.Endpoints.Select(e => new[]
            {
                e.HttpMethod, e.Route, e.Source, e.Handler, e.Owner ?? "",
                e.Traced ? J(e.Services) : "not traced", e.Traced ? J(e.Repositories) : "not traced", e.Traced ? J(e.Tables) : "not traced",
            }.Concat(withFrontend ? [e.CalledByFrontend is { Count: > 0 } callers ? J(callers) : "-"] : []).ToArray()));

        md.H2($"Services ({r.Services.Count})");
        md.Line("Bound to: for an interface, its DI implementations; for a class, the interfaces DI binds to it.");
        md.Table(["Service", "Kind", "Bound to", "Used by", "Classified by"],
            r.Services.Select(s => new[] { s.Name, s.Kind, J(s.BoundTo), J(s.UsedBy), s.RoleEvidence }));

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    public static string Render(DatabaseReport r)
    {
        var md = new Md();
        md.Title("Database Report", r.Header);

        md.H2("Totals");
        md.Table(["Item", "Count"], r.Totals.Select(c => new[] { c.Name, N(c.Value) }));

        md.H2($"Tables ({r.Tables.Count})");
        foreach (var t in r.Tables)
        {
            md.H3(t.Name);
            md.Line($"Primary key: {(t.PrimaryKey.Count == 0 ? "none" : string.Join(", ", t.PrimaryKey))}. " +
                    $"Read by: {(t.ReadBy.Count == 0 ? "nothing analyzed" : string.Join(", ", t.ReadBy))}. " +
                    $"Written by: {(t.WrittenBy.Count == 0 ? "nothing analyzed" : string.Join(", ", t.WrittenBy))}.");
            md.Table(["Column", "Type", "Null", "Notes"], t.Columns.Select(c => new[] { c.Name, c.DataType, c.Nullable ? "yes" : "no", J(c.Notes) }));
        }

        md.H2($"Views ({r.Views.Count})");
        md.Table(["View", "Analyzability", "Reads", "Read by", "Columns"],
            r.Views.Select(v => new[] { v.Name, v.Analyzability, J(v.Reads), J(v.ReadBy), J(v.Columns.Select(c => c.Name)) }));

        md.H2($"Stored procedures ({r.Procedures.Count})");
        Modules(md, r.Procedures);
        md.H2($"Functions ({r.Functions.Count})");
        Modules(md, r.Functions);

        md.H2($"Relationships: foreign keys ({r.ForeignKeys.Count})");
        md.Table(["Foreign key", "From", "To", "Columns", "On delete", "On update", "Notes"],
            r.ForeignKeys.Select(f => new[] { f.Name, f.FromTable, f.ToTable, J(f.Columns), f.OnDelete ?? "", f.OnUpdate ?? "", J(f.Notes) }));

        md.H2($"Relationships: EF Core entity mappings ({r.EntityMappings.Count})");
        md.Table(["Entity", "Table", "Rule", "Confidence"], r.EntityMappings.Select(m => new[] { m.Entity, m.Table, m.Rule, m.Confidence }));

        md.H2($"Relationships: C# data access ({r.CodeAccess.Count})");
        md.Table(["Member", "Object", "Access", "Technology", "Via", "Confidence"],
            r.CodeAccess.Select(a => new[] { a.Member, a.Object, a.Access, a.Technology, a.Via, a.Confidence }));

        md.H2($"Not referenced by code ({r.UnreferencedByCode.Count})");
        md.Line("Objects no analyzed C# code reaches, directly, through an EF mapping, or through the procedures it executes.");
        md.Bullets(r.UnreferencedByCode);

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    private static void Modules(Md md, IReadOnlyList<ModuleEntry> modules)
        => md.Table(["Name", "Analyzability", "Parameters", "Reads", "Writes", "Calls", "Executed / called by"],
            modules.Select(m => new[] { m.Name, m.Analyzability, J(m.Parameters), J(m.Reads), J(m.Writes), J(m.Calls), J(m.ExecutedBy) }));

    public static string Render(FrontendReport r)
    {
        var md = new Md();
        md.Title("Frontend Report", r.Header);
        md.Line(r.FrontendPath is null
            ? "No frontend was analyzed in this scan."
            : $"Frontend: `{r.FrontendPath}`. HTTP calls are linked to backend endpoints with the **{r.Configuration ?? "(default)"}** build configuration.");

        md.H2($"Apps ({r.Apps.Count})");
        md.Table(["App", "Builder", "Angular", "Configurations", "Default"],
            r.Apps.Select(a => new[] { a.Name, a.Builder ?? "", a.Angular ?? "", J(a.Configurations), a.DefaultConfiguration ?? "" }));

        md.H2($"Screens ({r.Screens.Count})");
        md.Line("Each route, what it shows, and down the stack: the backend endpoints it calls and the tables those reach.");
        md.Table(["Route", "Shows", "Guards", "Backend endpoints", "Tables"],
            r.Screens.Select(x => new[] { x.Route, x.Shows, J(x.Guards), J(x.Endpoints), J(x.Tables) }));

        md.H2($"Components ({r.Components.Count})");
        md.Table(["Name", "Kind", "Selector / pipe", "Template", "Renders / pipes", "Injects", "Shown by"],
            r.Components.Select(c => new[] { c.Name, c.Kind, c.Selector ?? "", c.Template ?? "", J(c.Renders), J(c.Injects), J(c.ShownBy) }));

        md.H2($"Services ({r.Services.Count})");
        md.Table(["Service", "providedIn", "HTTP calls", "Injected by"],
            r.Services.Select(x => new[] { x.Name, x.ProvidedIn ?? "", J(x.Calls), J(x.InjectedBy) }));

        md.H2($"HTTP calls ({r.HttpCalls.Count})");
        md.Line("Every frontend HTTP call and the backend endpoint it reaches. Medium: linked, but something could not be verified (see why).");
        md.Table(["Caller", "Method", "URL", "Endpoint", "Status", "Why"],
            r.HttpCalls.Select(c => new[] { c.Caller, c.Method ?? "?", c.Url, c.Endpoint ?? "-", c.Status == "Linked" ? $"Linked ({c.Confidence})" : c.Status, J(c.Reasons) }));

        md.H2($"Backend endpoints no frontend code calls ({r.UnusedEndpoints.Count})");
        md.Bullets(r.UnusedEndpoints);

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    public static string Render(ImpactReport r)
    {
        var md = new Md();
        md.Title($"Impact Analysis: {r.Target.Label}", r.Header);
        md.Line($"Target: **{Md.Escape(r.Target.Label)}** ({r.Target.Type}) `{r.Target.Id}`. Depth limit: {r.MaxDepth}.");
        md.Line("Everything that may be affected if the target changes, with the shortest path that explains each result. " +
                "`-EDGE->` follows an edge forwards and `<-EDGE-` walks it backwards (from the dependency to the dependent).");

        md.H2("Counts");
        md.Table(["Type", "Affected"], r.Counts.Select(c => new[] { c.Name, N(c.Value) }));

        foreach (var g in r.Groups)
        {
            md.H2($"{g.NodeType} ({g.Entries.Count})");
            md.Table(["Affected", "Depth", "Flags", "Why"], g.Entries.Select(e => new[]
            {
                e.Label, N(e.Depth), e.Flags == ResultFlags.None ? "" : e.Flags.ToString(), J(e.Details),
            }));
            md.Line("Paths:");
            md.Bullets(g.Entries.Select(e => e.Path), code: true);
        }

        md.H2($"Unknown ({r.Unknown.Count})");
        md.Line(r.Unknown.Count == 0
            ? "None: every database module this change could involve was fully analyzed."
            : "Not fully analyzable (e.g. dynamic SQL): neither claimed nor ruled out; review by hand.");
        md.Bullets(r.Unknown);

        if (r.Cycles.Count > 0)
        {
            md.H2($"Cycles ({r.Cycles.Count})");
            md.Bullets(r.Cycles);
        }

        md.Coverage(r.Coverage);
        return md.ToString();
    }

    private static string N(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string J(IEnumerable<string> values) => string.Join(", ", values);

    private sealed class Md
    {
        private readonly StringBuilder _text = new();

        public void Title(string title, ScanHeader h)
        {
            _text.Append("# ").Append(Escape(title)).Append("\n\n");
            Table(["Scan", "Started", "Completed", "Solution", "Database", "Schema", "Nodes", "Edges"],
                [[N((int)h.ScanId), h.StartedAt, h.CompletedAt ?? "(incomplete)", h.SolutionPath, h.DatabaseName ?? "(none)", N(h.SchemaVersion), N(h.NodeCount), N(h.EdgeCount)]]);
        }

        public void H2(string text) => _text.Append("## ").Append(Escape(text)).Append("\n\n");

        public void H3(string text) => _text.Append("### ").Append(Escape(text)).Append("\n\n");

        public void Line(string text) => _text.Append(text).Append("\n\n");

        /// <param name="code">Render each item as inline code (verbatim: entities are not decoded inside code spans).</param>
        public void Bullets(IEnumerable<string> items, bool code = false)
        {
            var any = false;
            foreach (var item in items)
            {
                _text.Append("- ").Append(code ? $"`{item.Replace('`', '\'')}`" : Escape(item)).Append('\n');
                any = true;
            }
            if (any)
                _text.Append('\n');
        }

        public void Table(string[] header, IEnumerable<string[]> rows)
        {
            var list = rows.ToList();
            if (list.Count == 0)
            {
                Line("None.");
                return;
            }
            _text.Append("| ").Append(string.Join(" | ", header)).Append(" |\n");
            _text.Append('|').Append(string.Join("|", header.Select(_ => "---"))).Append("|\n");
            foreach (var row in list)
                _text.Append("| ").Append(string.Join(" | ", row.Select(Escape))).Append(" |\n");
            _text.Append('\n');
        }

        public void Coverage(CoverageSection c)
        {
            H2("Coverage and diagnostics");
            Line($"Layers covered: {string.Join(", ", c.Layers)}.");
            H3($"Not analyzed, or analyzed only partly ({c.Gaps.Count})");
            Table(["Area", "Subject", "Why"], c.Gaps.Select(g => new[] { g.Area, g.Subject, g.Reason }));
            H3($"Diagnostics ({c.Diagnostics.Count})");
            Table(["Layer", "Severity", "Code", "Message", "Location"], c.Diagnostics.Select(d => new[] { d.Layer, d.Severity, d.Code, d.Message, d.Location ?? "" }));
        }

        /// <summary>Table-safe text: pipes escaped, angle brackets as entities (generic names), newlines flattened.</summary>
        public static string Escape(string text)
            => text.Replace("\r", "", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal)
                .Replace("|", "\\|", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

        public override string ToString() => _text.ToString().TrimEnd('\n') + "\n";
    }
}
