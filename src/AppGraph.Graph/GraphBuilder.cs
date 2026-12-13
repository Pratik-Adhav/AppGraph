using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppGraph.Core.Api;
using AppGraph.Core.Code;
using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;
using AppGraph.Core.Graph;
using AppGraph.Core.Inventory;
using AppGraph.Core.Links;
using AppGraph.Core.Relationships;
using ApiConfidence = AppGraph.Core.Api.Confidence;
using Confidence = AppGraph.Core.Graph.Confidence;

namespace AppGraph.Graph;

/// <summary>Everything one scan produced. Database layers are optional (no database configured).</summary>
public sealed record GraphInputs(
    ProjectInventory Projects,
    CodeAnalysisResult Code,
    ApiSurface Api,
    DatabaseInventory? Database = null,
    SqlRelationshipInventory? Sql = null,
    CodeDbLinkInventory? Links = null,
    FrontendInventory? Frontend = null,
    FrontendApiLinkInventory? FrontendLinks = null);

/// <summary>
/// Layer 4: merges every inventory into one graph, then validates it (no duplicate node IDs, no dangling edges). Pure.
/// </summary>
/// <remarks>
/// <para><b>Node IDs</b> are the layers' stable IDs prefixed with their kind (project:, package:, namespace:, type:, member:,
/// endpoint:, table:, view:, proc:, function:, column:), because the layers' IDs are only unique within a kind.</para>
/// <para><b>Types</b>: a class with a High-confidence role becomes Controller/Service/Repository; Low-confidence roles stay
/// Class with the hint in metadata; interfaces stay Interface. Records, structs, enums and delegates are Class (kind in
/// metadata). <b>Members</b> (methods, constructors, properties, operators, local functions) are Method nodes; calls to
/// compiler-synthesized members get Method nodes marked <c>synthesized</c>.</para>
/// <para><b>External</b> (framework/NuGet) types and members are not nodes; calls, usages, base types and interface
/// implementations that target them are kept in the owning node's metadata (<c>external*</c>).</para>
/// <para><b>Validation</b>: a duplicate node ID keeps the first node and reports GRAPH001; an edge whose source or target is
/// not a node is not written and is reported as GRAPH002; a repeated (source, type, target, key) reports GRAPH003. Nothing is
/// dropped silently.</para>
/// </remarks>
public static partial class GraphBuilder
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static class Ids
    {
        public static string Project(string id) => "project:" + id;
        public static string Package(string name) => "package:" + name;
        public static string Namespace(string id) => "namespace:" + id;
        public static string Type(string id) => "type:" + id;
        public static string Member(string id) => "member:" + id;
        public static string Endpoint(string id) => "endpoint:" + id;
        public static string Table(string id) => "table:" + id;
        public static string View(string id) => "view:" + id;
        public static string Procedure(string id) => "proc:" + id;
        public static string Function(string id) => "function:" + id;
        public static string Column(string id) => "column:" + id;

        /// <summary>An application of an Angular workspace: <c>fe-app:ui|sampleshop-ui</c>.</summary>
        public static string FrontendApp(string workspace, string project) => $"fe-app:{workspace}|{project}";

        /// <summary>A frontend symbol or member (tool ID <c>file#Name</c> / <c>file#Name.member</c>): <c>fe:ui|src/app/x.ts#X.open</c>.</summary>
        public static string Frontend(string workspace, string toolId) => $"fe:{workspace}|{toolId}";

        /// <summary>A client route (tool ID <c>route:/products/:id</c>): <c>fe-route:ui|/products/:id</c>; unmounted: <c>fe-route?:ui|file:line</c>.</summary>
        public static string ClientRoute(string workspace, string toolId)
        {
            var colon = toolId.IndexOf(':', StringComparison.Ordinal);
            return $"fe-{toolId[..colon]}:{workspace}|{toolId[(colon + 1)..]}";
        }
    }

    public static CodeGraph Build(GraphInputs inputs)
    {
        var b = new Builder();
        AddProjects(b, inputs.Projects);
        AddCode(b, inputs.Code, inputs.Api);
        AddRelationships(b, inputs.Code.Relationships);
        AddApi(b, inputs.Api);
        if (inputs.Database is { } db)
        {
            var dbIds = AddDatabase(b, db, inputs.Sql);
            if (inputs.Sql is { } sql)
                AddSql(b, sql, dbIds);
            if (inputs.Links is { } links)
                AddLinks(b, links, dbIds);
        }
        if (inputs.Frontend is { } frontend)
            AddFrontend(b, frontend, inputs.FrontendLinks);

        AddDiagnostics(b, inputs);
        return b.Validate();
    }

    // ================================================================== Layer 1

    private static void AddProjects(Builder b, ProjectInventory inventory)
    {
        foreach (var p in inventory.Projects)
        {
            b.Node(Ids.Project(p.Id), NodeTypes.Project, p.Name, p.Id, p.Id, null, new
            {
                kind = p.Kind,
                kindReason = p.KindReason,
                targetFrameworks = p.TargetFrameworks,
                sourceDocumentCount = p.SourceDocumentCount,
            });

            foreach (var r in p.ProjectReferences)
                b.Edge(Ids.Project(p.Id), Ids.Project(r.ProjectId), EdgeTypes.DependsOn, "", Confidence.High, new { targetFrameworks = r.TargetFrameworks });

            foreach (var package in p.PackageReferences)
            {
                b.Node(Ids.Package(package.Name), NodeTypes.Package, package.Name, null, null, null, new { }, allowDuplicate: true);
                b.Edge(Ids.Project(p.Id), Ids.Package(package.Name), EdgeTypes.References, package.Version ?? "", Confidence.High,
                    new { version = package.Version, targetFrameworks = package.TargetFrameworks });
            }
        }

        foreach (var s in inventory.SkippedProjects)
            b.Node(Ids.Project(s.Id), NodeTypes.Project, s.Name, s.Id, s.Id, null, new { skipped = s.Reason, detail = s.Detail });
    }

    // ================================================================== Layer 2a/2b

    private static void AddCode(Builder b, CodeAnalysisResult analysis, ApiSurface api)
    {
        var code = analysis.Code;
        var roles = api.TypeRoles.ToDictionary(r => r.TypeId, StringComparer.Ordinal);
        var controllers = api.Controllers.ToDictionary(c => c.TypeId, StringComparer.Ordinal);
        var externalBases = code.ExternalReferences.ToLookup(x => x.FromTypeId, StringComparer.Ordinal);
        var externalUses = analysis.Relationships.ExternalTypeUsages.ToLookup(u => u.FromTypeId, StringComparer.Ordinal);
        var externalCalls = analysis.Relationships.Calls.Where(c => c.TargetKind == CallTargetKind.External).ToLookup(c => c.CallerId, StringComparer.Ordinal);

        foreach (var ns in code.Namespaces)
        {
            b.Node(Ids.Namespace(ns.Id), NodeTypes.Namespace, ns.Name, ns.ProjectId, null, null, new { typeCount = ns.TypeCount });
            b.Edge(Ids.Project(ns.ProjectId), Ids.Namespace(ns.Id), EdgeTypes.Contains, "", Confidence.High, new { });
        }

        foreach (var t in code.Types)
        {
            var role = roles.GetValueOrDefault(t.Id);
            var nodeType = t.Kind == Core.Code.TypeKind.Interface ? NodeTypes.Interface
                : role is { Confidence: ApiConfidence.High } ? role.Role.ToString()
                : NodeTypes.Class;
            var first = t.Locations.FirstOrDefault();
            b.Node(Ids.Type(t.Id), nodeType, t.DisplayName, t.ProjectId, first?.Path, first?.StartLine, new
            {
                kind = t.Kind,
                metadataName = t.MetadataName,
                @namespace = t.Namespace,
                accessibility = t.Accessibility,
                typeParameters = t.TypeParameters,
                isPartial = t.IsPartial,
                isAbstract = t.IsAbstract,
                isSealed = t.IsSealed,
                isStatic = t.IsStatic,
                isImplicitlyDeclared = t.IsImplicitlyDeclared,
                locations = t.Locations,
                targetFrameworks = t.TargetFrameworks,
                role = role is null ? null : new { role = role.Role, confidence = role.Confidence, rule = role.Rule, evidence = role.Evidence },
                controller = controllers.GetValueOrDefault(t.Id) is { } c
                    ? new { name = c.Name, area = c.Area, isApiController = c.IsApiController, routeTemplates = c.RouteTemplates, detectedBy = c.DetectedBy }
                    : null,
                externalBaseTypes = Externals(externalBases[t.Id].Select(x => new { kind = x.Kind, metadataName = x.MetadataName, assembly = x.AssemblyName, display = x.TargetDisplay })),
                externalUses = Externals(externalUses[t.Id].Select(u => new { metadataName = u.Target.MetadataName, assembly = u.Target.AssemblyName, kinds = u.Kinds })),
                externalCalls = Externals(externalCalls[t.Id].Select(ExternalCall)), // field/property initializers
            });

            var parent = t.ContainingTypeId is { } containing ? Ids.Type(containing) : Ids.Namespace(t.NamespaceId);
            b.Edge(parent, Ids.Type(t.Id), EdgeTypes.Contains, "", Confidence.High, new { });
        }

        foreach (var m in code.Members)
        {
            var first = m.Locations.FirstOrDefault();
            b.Node(Ids.Member(m.Id), NodeTypes.Method, m.DisplaySignature, m.ProjectId, first?.Path, first?.StartLine, new
            {
                memberKind = m.Kind,
                documentationId = m.DocumentationId,
                name = m.Name,
                returnType = m.ReturnType,
                parameters = m.Parameters,
                typeParameters = m.TypeParameters,
                accessibility = m.Accessibility,
                isStatic = m.IsStatic,
                isAsync = m.IsAsync,
                isAbstract = m.IsAbstract,
                isVirtual = m.IsVirtual,
                isOverride = m.IsOverride,
                isSealed = m.IsSealed,
                isExtensionMethod = m.IsExtensionMethod,
                isPartial = m.IsPartial,
                isImplicitlyDeclared = m.IsImplicitlyDeclared,
                getter = m.Getter,
                setter = m.Setter,
                locations = m.Locations,
                targetFrameworks = m.TargetFrameworks,
                externalImplements = Externals(m.ImplementedInterfaceMembers.Where(r => r.IsExternal).Select(r => new { documentationId = r.DocumentationId, assembly = r.AssemblyName })),
                externalOverrides = m.OverriddenMember is { IsExternal: true } o ? new { documentationId = o.DocumentationId, assembly = o.AssemblyName } : null,
                externalCalls = Externals(externalCalls[m.Id].Select(ExternalCall)),
            });

            var parent = m.ContainingMemberId is { } containingMember ? Ids.Member(containingMember) : Ids.Type(m.ContainingTypeId);
            b.Edge(parent, Ids.Member(m.Id), EdgeTypes.Contains, "", Confidence.High, new { });

            foreach (var i in m.ImplementedInterfaceMembers.Where(r => r.MemberId is not null))
                b.Edge(Ids.Member(m.Id), Ids.Member(i.MemberId!), EdgeTypes.Implements, "", Confidence.High, new { });
            if (m.OverriddenMember is { MemberId: { } overridden })
                b.Edge(Ids.Member(m.Id), Ids.Member(overridden), EdgeTypes.Overrides, "", Confidence.High, new { });
        }

        // Compiler-synthesized call targets (implicit constructors, record members) get nodes so CALLS never dangle.
        foreach (var call in analysis.Relationships.Calls.Where(c => c.TargetKind == CallTargetKind.SynthesizedMember))
        {
            var id = Ids.Member(call.TargetMemberId!);
            b.Node(id, NodeTypes.Method, call.TargetDocumentationId, call.TargetMemberId!.Split('|')[0], null, null,
                new { synthesized = true, documentationId = call.TargetDocumentationId }, allowDuplicate: true);
            if (call.TargetTypeId is { } typeId)
                b.Edge(Ids.Type(typeId), id, EdgeTypes.Contains, "", Confidence.High, new { }, allowDuplicate: true);
        }
    }

    private static object ExternalCall(CallEdge c) => new { kind = c.Kind, documentationId = c.TargetDocumentationId, assembly = c.TargetAssembly, sites = c.Locations.Count };

    private static List<T>? Externals<T>(IEnumerable<T> items)
    {
        var list = items.ToList();
        return list.Count == 0 ? null : list;
    }

    // ================================================================== Layer 2c

    private static void AddRelationships(Builder b, RelationshipInventory r)
    {
        foreach (var t in r.TypeRelationships)
        {
            var type = t.Kind == TypeRelationshipKind.Inherits ? EdgeTypes.Inherits : EdgeTypes.Implements;
            b.Edge(Ids.Type(t.FromTypeId), Ids.Type(t.ToTypeId), type, "", Confidence.High, new { targetDisplay = t.TargetDisplay, targetFrameworks = t.TargetFrameworks });
        }

        foreach (var c in r.Calls.Where(c => c.TargetKind != CallTargetKind.External))
        {
            var source = c.CallerKind == CallerKind.TypeInitializer ? Ids.Type(c.CallerId) : Ids.Member(c.CallerId);
            b.Edge(source, Ids.Member(c.TargetMemberId!), EdgeTypes.Calls, $"{c.Kind}:{c.ReceiverTypeId}", Confidence.High, new
            {
                kind = c.Kind,
                receiverTypeId = c.ReceiverTypeId is null ? null : Ids.Type(c.ReceiverTypeId),
                callerKind = c.CallerKind,
                synthesizedTarget = c.TargetKind == CallTargetKind.SynthesizedMember ? true : (bool?)null,
                locations = c.Locations,
                targetFrameworks = c.TargetFrameworks,
            });
        }

        foreach (var u in r.TypeUsages)
            b.Edge(Ids.Type(u.FromTypeId), Ids.Type(u.Target.TypeId!), EdgeTypes.Uses, "", Confidence.High,
                new { kinds = u.Kinds, locations = u.Locations, targetFrameworks = u.TargetFrameworks });

        foreach (var d in r.DiBindings.Where(d => d.Service.TypeId is not null && d.Implementation?.TypeId is not null))
            b.Edge(Ids.Type(d.Service.TypeId!), Ids.Type(d.Implementation!.TypeId!), EdgeTypes.BindsTo, $"{d.Lifetime}:{d.Location.Path}:{d.Location.StartLine}", Confidence.High, new
            {
                lifetime = d.Lifetime,
                implementationKind = d.ImplementationKind,
                isTryAdd = d.IsTryAdd,
                serviceKey = d.ServiceKey,
                registeredIn = d.RegisteredInId,
                location = d.Location,
            });
    }

    // ================================================================== Layer 2d

    private static void AddApi(Builder b, ApiSurface api)
    {
        var lowControllers = api.Controllers.Where(c => c.Confidence == ApiConfidence.Low).Select(c => c.TypeId).ToHashSet(StringComparer.Ordinal);
        foreach (var e in api.Endpoints)
            b.Node(Ids.Endpoint(e.Id), NodeTypes.Endpoint, e.Id, null, null, null, new { httpMethod = e.HttpMethod, route = e.Route });

        foreach (var x in api.Exposes)
        {
            var confidence = x.ControllerTypeId is { } c && lowControllers.Contains(c) ? Confidence.Low : Confidence.High;
            b.Edge(Ids.Member(x.FromId), Ids.Endpoint(x.EndpointId), EdgeTypes.Exposes, $"{x.Source}:{x.ConventionalRouteName}", confidence, new
            {
                source = x.Source,
                handlerKind = x.HandlerKind,
                controllerTypeId = x.ControllerTypeId,
                conventionalRoute = x.ConventionalRouteName,
                location = x.Location,
                targetFrameworks = x.TargetFrameworks,
            });
        }
    }

    // ================================================================== Layer 3a

    /// <summary>Database object ID → node ID (tables, views, procedures, functions, columns).</summary>
    private static Dictionary<string, string> AddDatabase(Builder b, DatabaseInventory db, SqlRelationshipInventory? sql)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var modules = sql?.Modules.ToDictionary(m => m.ModuleId, StringComparer.Ordinal) ?? [];

        void Columns(string ownerNodeId, IReadOnlyList<DbColumn> columns)
        {
            foreach (var c in columns)
            {
                var id = Ids.Column(c.Id);
                ids[c.Id] = id;
                b.Node(id, NodeTypes.Column, c.Name, null, null, null, new
                {
                    ordinal = c.Ordinal,
                    dataType = c.DataType,
                    isNullable = c.IsNullable,
                    identity = c.Identity,
                    computed = c.ComputedDefinition,
                    isPersisted = c.ComputedDefinition is null ? (bool?)null : c.IsPersisted,
                    @default = c.DefaultDefinition,
                    defaultConstraint = c.DefaultConstraintName,
                });
                b.Edge(ownerNodeId, id, EdgeTypes.Contains, "", Confidence.High, new { });
            }
        }

        foreach (var t in db.Tables)
        {
            var id = Ids.Table(t.Id);
            ids[t.Id] = id;
            b.Node(id, NodeTypes.Table, t.Id, null, null, null, new { schema = t.Schema, primaryKey = t.PrimaryKey, uniqueConstraints = t.UniqueConstraints });
            Columns(id, t.Columns);
        }

        foreach (var v in db.Views)
        {
            var id = Ids.View(v.Id);
            ids[v.Id] = id;
            b.Node(id, NodeTypes.View, v.Id, null, null, null, new
            {
                schema = v.Schema,
                isSchemaBound = v.IsSchemaBound,
                analyzability = modules.GetValueOrDefault(v.Id)?.Analyzability,
                definition = v.Definition,
            });
            Columns(id, v.Columns);
        }

        foreach (var p in db.Procedures)
        {
            var id = Ids.Procedure(p.Id);
            ids[p.Id] = id;
            var module = modules.GetValueOrDefault(p.Id);
            b.Node(id, NodeTypes.StoredProcedure, p.Id, null, null, null, new
            {
                schema = p.Schema,
                parameters = p.Parameters,
                analyzability = module?.Analyzability,
                dynamicSqlLines = module?.DynamicSqlLines.Count > 0 ? module.DynamicSqlLines : null,
                definition = p.Definition,
            });
        }

        foreach (var f in db.Functions)
        {
            var id = Ids.Function(f.Id);
            ids[f.Id] = id;
            b.Node(id, NodeTypes.Function, f.Id, null, null, null, new
            {
                schema = f.Schema,
                kind = f.Kind,
                returnType = f.ReturnType,
                parameters = f.Parameters,
                analyzability = modules.GetValueOrDefault(f.Id)?.Analyzability,
                definition = f.Definition,
            });
            Columns(id, f.Columns);
        }

        // Foreign keys: table → table, and column → column, both REFERENCES (the SQL keyword).
        foreach (var fk in db.ForeignKeys)
        {
            var metadata = new { foreignKey = fk.Id, columns = fk.Columns, onDelete = fk.OnDelete, onUpdate = fk.OnUpdate, isDisabled = fk.IsDisabled, isNotTrusted = fk.IsNotTrusted };
            b.Edge(Ids.Table(fk.FromTableId), Ids.Table(fk.ToTableId), EdgeTypes.References, fk.Id, Confidence.High, metadata);
            foreach (var pair in fk.Columns)
                b.Edge(Ids.Column($"{fk.FromTableId}.{DbPart(pair.FromColumn)}"), Ids.Column($"{fk.ToTableId}.{DbPart(pair.ToColumn)}"),
                    EdgeTypes.References, fk.Id, Confidence.High, new { foreignKey = fk.Id });
        }

        return ids;
    }

    /// <summary>Same quoting rule as the database layer's IDs (bare when a regular identifier).</summary>
    private static string DbPart(string name)
    {
        var regular = name.Length > 0 && !char.IsDigit(name[0]) && name.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '@' or '#' or '$');
        return regular ? name : "[" + name.Replace("]", "]]") + "]";
    }

    // ================================================================== Layer 3b

    private static void AddSql(Builder b, SqlRelationshipInventory sql, Dictionary<string, string> ids)
    {
        string Node(string dbId) => ids.GetValueOrDefault(dbId) ?? "unknown:" + dbId; // unknown → reported as dangling

        foreach (var r in sql.Reads)
            b.Edge(Node(r.ModuleId), Node(r.ObjectId), EdgeTypes.Reads, "", Confidence.High, new { lines = r.Lines });

        foreach (var w in sql.Writes)
            b.Edge(Node(w.ModuleId), Node(w.ObjectId), EdgeTypes.Writes, w.Operation.ToString(), Confidence.High, new { operation = w.Operation, columns = w.Columns, lines = w.Lines });

        foreach (var c in sql.Calls.Where(c => c.TargetId is not null))
            b.Edge(Node(c.ModuleId), Node(c.TargetId!), EdgeTypes.Calls, "", Confidence.High, new { targetKind = c.TargetKind, lines = c.Lines });

        foreach (var c in sql.ColumnAccesses)
        {
            var type = c.Access == ColumnAccessKind.Read ? EdgeTypes.Reads : EdgeTypes.Writes;
            b.Edge(Node(c.ModuleId), Node(c.ColumnId), type, c.Operation?.ToString() ?? "", Confidence.High, new { operation = c.Operation, lines = c.Lines });
        }
    }

    // ================================================================== Layer 3c

    private static void AddLinks(Builder b, CodeDbLinkInventory links, Dictionary<string, string> ids)
    {
        string Node(string dbId) => ids.GetValueOrDefault(dbId) ?? "unknown:" + dbId;

        var conventionMapped = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in links.EfMappings.Where(m => m.TableId is not null))
        {
            var convention = m.Rule is EfMappingRule.DbSetPropertyName or EfMappingRule.TypeName;
            if (convention)
                conventionMapped.Add(m.TableId!);
            b.Edge(Ids.Type(m.EntityTypeId), Node(m.TableId!), EdgeTypes.MapsTo, m.ContextTypeId, convention ? Confidence.Medium : Confidence.High,
                new { context = m.ContextTypeId, rule = m.Rule, mappedName = m.MappedName, targetFrameworks = m.TargetFrameworks });
        }

        foreach (var x in links.Executes)
            b.Edge(Ids.Member(x.MemberId), Node(x.ProcedureId), EdgeTypes.Executes, $"{x.Technology}:{x.Via}", Confidence.High,
                new { technology = x.Technology, via = x.Via, locations = x.Locations, targetFrameworks = x.TargetFrameworks });

        foreach (var a in links.TableAccesses)
        {
            var type = a.Access == TableAccessKind.Read ? EdgeTypes.Reads : EdgeTypes.Writes;
            var key = $"{a.Operation}:{a.Technology}:{a.Via}";
            // Accesses resolved through a convention-based EF mapping inherit its medium confidence.
            var confidence = a.Via == LinkVia.EfEntity && conventionMapped.Contains(a.ObjectId) ? Confidence.Medium : Confidence.High;
            var metadata = new { operation = a.Operation, technology = a.Technology, via = a.Via, columns = a.Columns, locations = a.Locations, targetFrameworks = a.TargetFrameworks };
            b.Edge(Ids.Member(a.MemberId), Node(a.ObjectId), type, key, confidence, metadata);
            foreach (var column in a.Columns)
                b.Edge(Ids.Member(a.MemberId), Node(column), type, key, confidence, new { operation = a.Operation, technology = a.Technology, via = a.Via });
        }
    }

    // ================================================================== diagnostics

    private static void AddDiagnostics(Builder b, GraphInputs inputs)
    {
        void Add(string layer, IEnumerable<AnalysisDiagnostic> diagnostics)
        {
            foreach (var d in diagnostics)
            {
                var location = d.Location is { } l ? $"{l.Path}:{l.StartLine}" : null;
                b.Diagnostic(new GraphDiagnostic(layer, d.Severity.ToString(), d.Code, d.Message, d.ProjectId, location));
            }
        }

        Add("Discovery", inputs.Projects.AllDiagnostics);
        Add("CodeAnalysis", inputs.Code.Code.Diagnostics);

        // Generated code is excluded from the graph; record what was left out so reports can state it.
        foreach (var x in inputs.Code.Code.ExcludedTypes)
            b.Diagnostic(new GraphDiagnostic("CodeAnalysis", "Info", DiagnosticCodes.GeneratedCodeExcluded,
                $"Generated type '{x.Id}' excluded ({x.Reason}: {x.Detail}).", x.ProjectId, null));
        foreach (var x in inputs.Code.Code.ExcludedMembers)
            b.Diagnostic(new GraphDiagnostic("CodeAnalysis", "Info", DiagnosticCodes.GeneratedCodeExcluded,
                $"Generated member '{x.Id}' excluded ({x.Reason}: {x.Detail}).", x.ProjectId, null));
        Add("Relationships", inputs.Code.Relationships.Diagnostics);
        Add("ApiSurface", inputs.Api.Diagnostics);
        if (inputs.Database is { } db) Add("Database", db.Diagnostics);
        if (inputs.Sql is { } sql) Add("SqlModules", sql.Diagnostics);
        if (inputs.Links is { } links) Add("Links", links.Diagnostics);
        if (inputs.Frontend is { } frontend) Add("Frontend", frontend.Diagnostics);
        if (inputs.FrontendLinks is { } frontendLinks) Add("FrontendLinks", frontendLinks.Diagnostics);
    }

    // ================================================================== builder + validation

    private sealed class Builder
    {
        private readonly List<GraphNode> _nodes = [];
        private readonly List<GraphEdge> _edges = [];
        private readonly HashSet<(string, string, string, string)> _allowedDuplicateEdges = [];
        private readonly HashSet<string> _allowedDuplicateNodes = new(StringComparer.Ordinal);
        private readonly List<GraphDiagnostic> _diagnostics = [];

        public void Node(string id, string type, string name, string? projectId, string? file, int? line, object metadata, bool allowDuplicate = false)
        {
            if (allowDuplicate)
            {
                if (!_allowedDuplicateNodes.Add(id))
                    return; // same node declared from several places (a package used by many projects)
            }
            _nodes.Add(new GraphNode(id, type, name, projectId, file, line, JsonSerializer.Serialize(metadata, Json)));
        }

        public void Edge(string source, string target, string type, string key, string confidence, object metadata, bool allowDuplicate = false)
        {
            if (allowDuplicate && !_allowedDuplicateEdges.Add((source, type, target, key)))
                return;
            _edges.Add(new GraphEdge(source, target, type, key, confidence, JsonSerializer.Serialize(metadata, Json)));
        }

        public void Diagnostic(GraphDiagnostic diagnostic) => _diagnostics.Add(diagnostic);

        public CodeGraph Validate() => GraphBuilder.Validate(_nodes, _edges, _diagnostics);
    }

    /// <summary>Removes duplicates and dangling edges, reporting each (GRAPH001-003), and sorts deterministically.</summary>
    internal static CodeGraph Validate(IEnumerable<GraphNode> nodes, IEnumerable<GraphEdge> edges, IEnumerable<GraphDiagnostic> diagnostics)
    {
        var report = new List<GraphDiagnostic>(diagnostics);
        var byId = new Dictionary<string, GraphNode>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            if (!byId.TryAdd(node.Id, node))
                report.Add(new GraphDiagnostic("Graph", "Error", DiagnosticCodes.DuplicateNode,
                    $"Node ID '{node.Id}' is produced twice ({byId[node.Id].Type} and {node.Type}); the first is kept.", node.ProjectId, null));
        }

        var keys = new HashSet<(string, string, string, string)>();
        var kept = new List<GraphEdge>();
        foreach (var edge in edges)
        {
            var missing = new[] { edge.SourceId, edge.TargetId }.Where(id => !byId.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                report.Add(new GraphDiagnostic("Graph", "Error", DiagnosticCodes.DanglingEdge,
                    $"{edge.Type} edge {edge.SourceId} -> {edge.TargetId} references missing node(s) {string.Join(", ", missing)}; not written.", null, null));
                continue;
            }
            if (!keys.Add((edge.SourceId, edge.Type, edge.TargetId, edge.Key)))
            {
                report.Add(new GraphDiagnostic("Graph", "Error", DiagnosticCodes.DuplicateEdge,
                    $"{edge.Type} edge {edge.SourceId} -> {edge.TargetId} (key '{edge.Key}') is produced twice; the first is kept.", null, null));
                continue;
            }
            kept.Add(edge);
        }

        return new CodeGraph(
            byId.Values.OrderBy(n => n.Id, StringComparer.Ordinal).ToList(),
            kept.OrderBy(e => e.SourceId, StringComparer.Ordinal).ThenBy(e => e.Type, StringComparer.Ordinal)
                .ThenBy(e => e.TargetId, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal).ToList(),
            report);
    }
}
