using AppGraph.Core.Frontend;
using AppGraph.Core.Graph;
using Confidence = AppGraph.Core.Graph.Confidence;

namespace AppGraph.Graph;

/// <summary>
/// Stage 7f: the Angular frontend in the same graph as the backend and the database.
/// </summary>
/// <remarks>
/// <para><b>Nodes</b>: FrontendApp (angular.json project); Component, Directive, Pipe, NgModule, ClientService (@Injectable);
/// ClientRoute; plain TypeScript classes/enums as Class, interfaces/type aliases as Interface, members and top-level functions
/// as Method, exported constants as Variable. Frontend IDs always start with <c>fe</c>: <c>fe-app:ws|project</c>,
/// <c>fe:ws|file#Name[.member]</c>, <c>fe-route:ws|/full/path</c>. Metadata omits defaults (public, prefix, exported, ...)
/// to keep the graph compact.</para>
/// <para><b>Edges</b>: CONTAINS (app → symbol → member, parent route → child route), CALLS (code, and template calls with key
/// <c>template:&lt;event&gt;</c>), INJECTS, RENDERS (template element → component/directive), USES (pipes, imports, NgModule
/// declarations/exports, route guards and resolvers), ROUTES_TO (route → component, redirect → route), NAVIGATES
/// (navigate / routerLink → route), BOOTSTRAPS (app → root component), INHERITS/IMPLEMENTS, and CALLS_API
/// (frontend method → backend endpoint, with the link's confidence).</para>
/// <para><b>Not edges</b>: external targets (HttpClient, RouterLink, CurrencyPipe, ...), unresolved or local calls, and
/// unlinked HTTP calls / navigations are kept in the owning node's metadata, never dropped.</para>
/// </remarks>
public static partial class GraphBuilder
{
    private static void AddFrontend(Builder b, FrontendInventory f, FrontendApiLinkInventory? links)
    {
        var ws = f.WorkspaceId;
        string Fe(string toolId) => Ids.Frontend(ws, toolId);
        var extra = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        void Add(string nodeId, string key, object value)
        {
            if (!extra.TryGetValue(nodeId, out var map))
                extra[nodeId] = map = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!map.TryGetValue(key, out var existing))
                map[key] = new List<object> { value };
            else
                ((List<object>)existing).Add(value);
        }
        void Set(string nodeId, string key, object value)
        {
            if (!extra.TryGetValue(nodeId, out var map))
                extra[nodeId] = map = new Dictionary<string, object>(StringComparer.Ordinal);
            map[key] = value;
        }

        var appOfFile = f.Files.ToDictionary(x => x.Path, x => Ids.FrontendApp(ws, x.Projects[0]), StringComparer.Ordinal);
        var symbolIds = new HashSet<string>(f.Symbols.Select(s => s.Id).Concat(f.Symbols.SelectMany(s => s.Members.Select(m => m.Id))), StringComparer.Ordinal);
        string? Node(string toolId) => symbolIds.Contains(toolId) ? Fe(toolId) : null;
        static object Ext(SymbolReference r) => new { name = r.Name, module = r.Module, via = r.Via };
        static string FileOf(string toolId) => toolId.Contains('#', StringComparison.Ordinal) ? toolId[..toolId.IndexOf('#', StringComparison.Ordinal)] : toolId;

        // ---------------------------------------------------------------- edges first (their metadata goes onto nodes)

        foreach (var s in f.Symbols)
        {
            foreach (var r in s.Extends.Concat(s.Implements))
            {
                if (r.SymbolId is { } target && Node(target) is { } t)
                    b.Edge(Fe(s.Id), t, s.Implements.Contains(r) ? EdgeTypes.Implements : EdgeTypes.Inherits, "", Confidence.High, new { });
                else
                    Add(Fe(s.Id), s.Implements.Contains(r) ? "externalImplements" : "externalExtends", Ext(r));
            }
            if (s.Angular is { } a)
            {
                foreach (var (list, key) in new[] { (a.Imports, "import"), (a.Providers, "provider"), (a.Declarations, "declaration"), (a.Exports, "export"), (a.Bootstrap, "bootstrap") })
                {
                    foreach (var r in list)
                    {
                        if (r.SymbolId is { } target && Node(target) is { } t)
                            b.Edge(Fe(s.Id), t, EdgeTypes.Uses, key, Confidence.High, new { via = r.Via }, allowDuplicate: true);
                        else
                            Add(Fe(s.Id), $"external{char.ToUpperInvariant(key[0])}{key[1..]}s", Ext(r));
                    }
                }
            }
        }

        foreach (var i in f.Injections)
        {
            if (Node(i.Symbol) is not { } source)
                continue;
            var key = i.Parameter ?? (i.Member is { } m ? m[(m.LastIndexOf('.') + 1)..] : "");
            if (i.Token.SymbolId is { } target && Node(target) is { } t)
                b.Edge(source, t, EdgeTypes.Injects, key, Confidence.High, new { kind = i.Kind, optional = i.Optional ? true : (bool?)null, flags = i.Flags.Count > 0 ? i.Flags : null, line = i.Line });
            else
                Add(source, "externalInjections", new { token = i.Token.Name, module = i.Token.Module, member = key, kind = i.Kind, optional = i.Optional ? true : (bool?)null });
        }

        foreach (var c in f.Calls)
        {
            var source = Node(c.From);
            var owner = source ?? (appOfFile.TryGetValue(c.From, out var app) ? app : null); // module-level code: on the app
            if (owner is null)
                continue;
            if (c.Target.Resolution == ReferenceResolution.Solution && source is not null && c.Target.SymbolId is { } target && Node(target) is { } t)
            {
                b.Edge(source, t, EdgeTypes.Calls, c.Kind.ToString(), Confidence.High, new { lines = c.Lines });
                continue;
            }
            var entry = new { name = c.Target.Name, module = c.Target.Module, kind = c.Kind == FrontendCallKind.New ? "New" : null, lines = c.Lines, from = source is null ? c.From : null };
            Add(owner, c.Target.Resolution switch
            {
                ReferenceResolution.External => "externalCalls",
                ReferenceResolution.Local => "localCalls",
                ReferenceResolution.Solution => "moduleCalls",
                _ => "unresolvedCalls",
            }, entry);
        }

        foreach (var t in f.Templates.Where(t => t.ErrorCount > 0))
            Set(Fe(t.Component), "templateErrors", t.ErrorCount);

        foreach (var u in f.TemplateUsages)
        {
            var source = Fe(u.Component);
            var inputs = u.Inputs.Select(i => i.MemberId is null ? i.Name : $"{i.Name}={Fe(i.MemberId)}").ToList();
            if (u.Target.SymbolId is { } target && Node(target) is { } t)
                b.Edge(source, t, EdgeTypes.Renders, u.Element, Confidence.High,
                    new { inputs = inputs.Count > 0 ? inputs : null, outputs = u.Outputs.Count > 0 ? u.Outputs : null, lines = u.Lines });
            else
                Add(source, "externalRenders", new { name = u.Target.Name, module = u.Target.Module, element = u.Element, inputs = inputs.Count > 0 ? inputs : null, lines = u.Lines });
        }

        foreach (var c in f.TemplateCalls)
        {
            var source = Fe(c.Component);
            if (c.MemberId is { } member && Node(member) is { } t)
                b.Edge(source, t, EdgeTypes.Calls, $"template:{c.Trigger}", Confidence.High, new { name = c.Name, lines = c.Lines });
            else
                Add(source, "unresolvedTemplateCalls", new { name = c.Name, trigger = c.Trigger, lines = c.Lines });
        }

        foreach (var p in f.TemplatePipes)
        {
            var source = Fe(p.Component);
            if (p.Pipe?.SymbolId is { } target && Node(target) is { } t)
                b.Edge(source, t, EdgeTypes.Uses, "pipe", Confidence.High, new { name = p.Name, lines = p.Lines });
            else if (p.Pipe is { } external)
                Add(source, "externalPipes", new { name = p.Name, pipe = external.Name, module = external.Module });
            else
                Add(source, "unknownPipes", new { name = p.Name, lines = p.Lines });
        }

        // Routes: a tree under the app that defines the root routes; ROUTES_TO components, lazy components and redirect targets.
        var routeById = f.Routes.ToDictionary(r => r.Id, StringComparer.Ordinal);
        foreach (var r in f.Routes)
        {
            var id = Ids.ClientRoute(ws, r.Id);
            var parent = r.Parent is { } p ? Ids.ClientRoute(ws, p) : appOfFile.GetValueOrDefault(r.DefinedIn.Path);
            if (parent is not null)
                b.Edge(parent, id, EdgeTypes.Contains, "", Confidence.High, new { });
            foreach (var (target, key) in new[] { (r.Component, "component"), (r.LoadComponent, "lazy") })
            {
                if (target is null)
                    continue;
                if (target.SymbolId is { } sid && Node(sid) is { } t)
                    b.Edge(id, t, EdgeTypes.RoutesTo, key, Confidence.High, new { });
                else
                    Add(id, "unresolvedTargets", new { name = target.Name, module = target.Module, key });
            }
            if (r.RedirectFullPath is { } redirect)
            {
                var targetRoute = f.Routes.FirstOrDefault(x => x.Mounted && x.FullPath == redirect && (x.Component is not null || x.LoadComponent is not null || x.RedirectTo is not null));
                if (targetRoute is not null)
                    b.Edge(id, Ids.ClientRoute(ws, targetRoute.Id), EdgeTypes.RoutesTo, "redirect", Confidence.High, new { });
                else
                    Add(id, "unresolvedTargets", new { name = redirect, key = "redirect" });
            }
            foreach (var g in r.Guards)
            {
                if (g.Ref.SymbolId is { } sid && Node(sid) is { } t)
                    b.Edge(id, t, EdgeTypes.Uses, g.Kind, Confidence.High, new { });
                else
                    Add(id, "externalGuards", new { kind = g.Kind, name = g.Ref.Name, module = g.Ref.Module });
            }
            foreach (var v in r.Resolvers)
            {
                if (v.Ref.SymbolId is { } sid && Node(sid) is { } t)
                    b.Edge(id, t, EdgeTypes.Uses, $"resolve:{v.Key}", Confidence.High, new { });
                else
                    Add(id, "externalResolvers", new { key = v.Key, name = v.Ref.Name, module = v.Ref.Module });
            }
        }

        foreach (var n in f.Navigations)
        {
            var source = Node(n.From);
            if (source is null)
                continue;
            if (n.RouteId is { } routeId && routeById.ContainsKey(routeId))
                b.Edge(source, Ids.ClientRoute(ws, routeId), EdgeTypes.Navigates, n.Method,
                    n.Resolution == NavigationResolution.Wildcard ? Confidence.Medium : Confidence.High, new { pattern = n.Pattern, line = n.Line }, allowDuplicate: true);
            else
                Add(source, "navigations", new { method = n.Method, pattern = n.Pattern, resolution = n.Resolution, line = n.Line });
        }

        foreach (var boot in f.Bootstrap)
        {
            if (!appOfFile.TryGetValue(boot.File, out var app))
                continue;
            if (boot.Root.SymbolId is { } sid && Node(sid) is { } t)
                b.Edge(app, t, EdgeTypes.Bootstraps, boot.Kind.ToString(), Confidence.High, new { config = boot.Config?.SymbolId is { } c ? Fe(c) : boot.Config?.Name, line = boot.Line });
            else
                Add(app, "bootstrap", new { root = boot.Root.Name, module = boot.Root.Module });
        }

        // HTTP: linked calls are CALLS_API edges to backend endpoints (one per member, endpoint and method, with every line);
        // the others stay on the calling member with their status.
        var linked = links?.Links.Where(l => l.Status == ApiLinkStatus.Linked && l.EndpointId is not null).ToList() ?? [];
        foreach (var group in linked.GroupBy(l => (l.From, l.EndpointId, l.HttpMethod)))
        {
            if (Node(group.Key.From) is not { } source)
                continue;
            var first = group.First();
            var medium = group.Any(l => l.Confidence == ApiLinkConfidence.Medium);
            b.Edge(source, Ids.Endpoint(group.Key.EndpointId!), EdgeTypes.CallsApi, group.Key.HttpMethod ?? "", medium ? Confidence.Medium : Confidence.High, new
            {
                url = first.Url,
                configuration = first.Configuration,
                reasons = group.SelectMany(l => l.Reasons).Distinct().ToList() is { Count: > 0 } reasons ? reasons : null,
                lines = group.Select(l => l.Line).Distinct().Order().ToList(),
            });
        }
        var linkedCalls = linked.Select(l => (l.From, l.Line)).ToHashSet();
        foreach (var call in f.HttpCalls)
        {
            if (linkedCalls.Contains((call.From, call.Line)))
                continue;
            var owner = Node(call.From) ?? appOfFile.GetValueOrDefault(FileOf(call.From));
            if (owner is null)
                continue;
            var link = links?.Links.FirstOrDefault(l => l.From == call.From && l.Line == call.Line);
            Add(owner, "http", new
            {
                client = call.Client == HttpClientKind.Fetch ? "fetch" : null,
                method = call.Method,
                url = link?.Url ?? call.Urls.FirstOrDefault()?.Pattern,
                status = link?.Status.ToString() ?? "NotLinked",
                reasons = link?.Reasons is { Count: > 0 } r ? r : null,
                line = call.Line,
            });
        }
        foreach (var rewrite in f.UrlRewrites)
        {
            if (Node(rewrite.From) is { } owner)
                Set(owner, "rewritesUrls", true);
        }

        // ---------------------------------------------------------------- nodes

        object Meta(string nodeId, Dictionary<string, object?> core)
        {
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var (k, v) in core)
            {
                if (v is not null && v is not System.Collections.ICollection { Count: 0 })
                    map[k] = v;
            }
            if (extra.TryGetValue(nodeId, out var more))
            {
                foreach (var (k, v) in more)
                {
                    if (v is not null)
                        map[k] = v;
                }
            }
            return map;
        }

        foreach (var p in f.Projects)
        {
            var id = Ids.FrontendApp(ws, p.Name);
            b.Node(id, NodeTypes.FrontendApp, p.Name, null, p.Root.Length == 0 ? "." : p.Root, null, Meta(id, new()
            {
                ["framework"] = f.Framework,
                ["workspace"] = ws,
                ["projectType"] = p.ProjectType,
                ["builder"] = p.Builder,
                ["tsConfig"] = p.TsConfig,
                ["entry"] = p.Entry,
                ["angular"] = f.Versions.AngularInstalled ?? f.Versions.AngularDeclared,
                ["defaultConfiguration"] = p.DefaultConfiguration,
                ["configurations"] = p.Configurations.Select(c => new { name = c.Name, fileReplacements = c.FileReplacements.Count > 0 ? c.FileReplacements : null }).ToList(),
                ["sourceFiles"] = p.SourceFiles.Count,
            }));
        }

        foreach (var s in f.Symbols)
        {
            var id = Fe(s.Id);
            var a = s.Angular;
            var type = a?.Kind switch
            {
                AngularKind.Component => NodeTypes.Component,
                AngularKind.Directive => NodeTypes.Directive,
                AngularKind.Pipe => NodeTypes.Pipe,
                AngularKind.NgModule => NodeTypes.NgModule,
                AngularKind.Injectable => NodeTypes.ClientService,
                _ => s.Kind switch
                {
                    FrontendSymbolKind.Interface or FrontendSymbolKind.TypeAlias => NodeTypes.Interface,
                    FrontendSymbolKind.Function => NodeTypes.Method,
                    FrontendSymbolKind.Variable => NodeTypes.Variable,
                    _ => NodeTypes.Class,
                },
            };
            b.Node(id, type, s.Name, null, s.File, s.Location.StartLine, Meta(id, new()
            {
                ["kind"] = s.Kind is FrontendSymbolKind.Enum or FrontendSymbolKind.TypeAlias or FrontendSymbolKind.Function ? s.Kind.ToString() : null,
                ["exported"] = s.Exported ? null : false,
                ["isDefault"] = s.IsDefault ? true : null,
                ["confidence"] = a?.Confidence == DetectionConfidence.Medium ? "medium" : null,
                ["selector"] = a?.Selector,
                ["exportAs"] = a?.ExportAs,
                ["standalone"] = a?.Kind is AngularKind.Component or AngularKind.Directive or AngularKind.Pipe ? a.Standalone : null,
                ["standaloneSource"] = a?.StandaloneSource?.ToString(),
                ["template"] = a?.Template is { } t ? new { path = t.Path, inline = t.Inline ? true : (bool?)null, line = t.StartLine } : null,
                ["styleUrls"] = a?.StyleUrls,
                ["pipeName"] = a?.PipeName,
                ["pure"] = a?.Kind == AngularKind.Pipe ? a.Pure : null,
                ["providedIn"] = a?.ProvidedIn,
                ["apps"] = f.Files.FirstOrDefault(x => x.Path == s.File)?.Projects is { Count: > 1 } apps ? apps : null,
                ["members"] = s.Kind == FrontendSymbolKind.Enum ? s.Members.Select(m => m.Name).ToList() : null,
            }));
            if (appOfFile.TryGetValue(s.File, out var container))
                b.Edge(container, id, EdgeTypes.Contains, "", Confidence.High, new { });

            if (s.Kind == FrontendSymbolKind.Enum)
                continue;
            foreach (var m in s.Members)
            {
                var mid = Fe(m.Id);
                b.Node(mid, NodeTypes.Method, m.Name, null, s.File, m.Line, Meta(mid, new()
                {
                    ["memberKind"] = m.Kind.ToString(),
                    ["access"] = m.Access is "public" or null ? null : m.Access,
                    ["static"] = m.Static ? true : null,
                    ["async"] = m.Async ? true : null,
                    ["readonly"] = m.Readonly ? true : null,
                    ["type"] = m.Type,
                    ["decorators"] = m.Decorators,
                    ["signal"] = m.Signal,
                    ["lifecycleHook"] = m.LifecycleHook ? true : null,
                    ["parameters"] = m.Parameters.Select(x => new { name = x.Name, type = x.Type, optional = x.Optional ? true : (bool?)null, property = x.Property }).ToList(),
                }));
                b.Edge(id, mid, EdgeTypes.Contains, "", Confidence.High, new { });
            }
        }

        foreach (var r in f.Routes)
        {
            var id = Ids.ClientRoute(ws, r.Id);
            b.Node(id, NodeTypes.ClientRoute, r.FullPath ?? r.Path ?? "", null, r.DefinedIn.Path, r.DefinedIn.StartLine, Meta(id, new()
            {
                ["path"] = r.Path,
                ["fullPath"] = r.FullPath,
                ["mounted"] = r.Mounted ? null : false,
                ["pathMatch"] = r.PathMatch == "prefix" ? null : r.PathMatch,
                ["redirectTo"] = r.RedirectTo,
                ["redirectFullPath"] = r.RedirectFullPath,
                ["outlet"] = r.Outlet,
                ["title"] = r.Title,
                ["loadChildren"] = r.LoadChildren is { } lc ? (lc.SymbolId is { } sid ? Fe(sid) : lc.Name) : null,
            }));
        }
    }
}
