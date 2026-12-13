using AppGraph.Query;

namespace AppGraph.Reports;

// Every report is a plain model. The JSON output is the serialized model; the Markdown output is rendered from the same
// object, so the two can never disagree. All lists are ordered deterministically (ordinal).

/// <summary>Which scan a report describes.</summary>
public sealed record ScanHeader(
    long ScanId,
    string StartedAt,
    string? CompletedAt,
    string SolutionPath,
    string? DatabaseName,
    int SchemaVersion,
    int NodeCount,
    int EdgeCount);

/// <summary>Something the analysis could not see, or saw only partly, and why.</summary>
/// <param name="Area">e.g. <c>Project</c>, <c>Generated code</c>, <c>Dynamic SQL</c>.</param>
public sealed record CoverageGap(string Area, string Subject, string Reason);

public sealed record ReportDiagnostic(string Layer, string Severity, string Code, string Message, string? Location);

/// <summary>What could not be analyzed (gaps) and the analysis diagnostics of the layers the report covers.</summary>
public sealed record CoverageSection(IReadOnlyList<string> Layers, IReadOnlyList<CoverageGap> Gaps, IReadOnlyList<ReportDiagnostic> Diagnostics);

public sealed record Count(string Name, int Value);

// ====================================================================== 1. Solution summary

public sealed record SolutionSummaryReport(
    ScanHeader Header,
    IReadOnlyList<Count> Totals,
    IReadOnlyList<ProjectSummary> Projects,
    IReadOnlyList<TypeSummary> Classes,
    IReadOnlyList<TypeSummary> Interfaces,
    IReadOnlyList<MethodSummary> Methods,
    CoverageSection Coverage);

/// <param name="Skipped">Why the project was not analyzed; null when it was.</param>
public sealed record ProjectSummary(
    string Id,
    string Name,
    string? Kind,
    IReadOnlyList<string> TargetFrameworks,
    int SourceDocuments,
    int Namespaces,
    int Classes,
    int Interfaces,
    int Methods,
    string? Skipped);

/// <param name="Kind">C# kind: Class, Record, RecordStruct, Struct, Enum, Interface.</param>
/// <param name="Role">Graph role: Controller, Service, Repository, or the role hint of an interface; null for plain types.</param>
public sealed record TypeSummary(
    string Id,
    string Name,
    string Namespace,
    string Project,
    string Kind,
    string? Role,
    string Accessibility,
    IReadOnlyList<string> Modifiers,
    int Members,
    string? Location);

/// <param name="Kind">Method, Constructor, Property, LocalFunction, ..., or Synthesized (compiler-generated, no source).</param>
public sealed record MethodSummary(
    string Id,
    string Type,
    string Signature,
    string Kind,
    string? Accessibility,
    IReadOnlyList<string> Modifiers,
    string? Location);

// ====================================================================== 2. Dependencies

public sealed record DependencyReport(
    ScanHeader Header,
    IReadOnlyList<ProjectDependency> ProjectDependencies,
    IReadOnlyList<PackageReference> Packages,
    IReadOnlyList<TypeDependency> TypeDependencies,
    IReadOnlyList<TypeCoupling> TypeCoupling,
    IReadOnlyList<DiBinding> DiBindings,
    IReadOnlyList<MethodDependency> MethodDependencies,
    IReadOnlyList<Cycle> Cycles,
    CoverageSection Coverage);

public sealed record ProjectDependency(string From, string To, IReadOnlyList<string> TargetFrameworks);

public sealed record PackageReference(string Project, string Package, string? Version);

/// <param name="Kind">USES, INHERITS or IMPLEMENTS.</param>
/// <param name="Usage">For USES: how the type is used (Field, ConstructorInjection, Parameter, ...).</param>
public sealed record TypeDependency(string From, string To, string Kind, IReadOnlyList<string> Usage);

/// <summary>Per type: how many solution types it depends on (efferent) and how many depend on it (afferent).</summary>
public sealed record TypeCoupling(string Type, string Role, int DependsOn, int DependedOnBy);

public sealed record DiBinding(string Service, string Implementation, string Lifetime, string? Location);

/// <param name="Kind">Invocation, PropertyGet, ObjectCreation, ...</param>
/// <param name="Receiver">Static type of the receiver expression, when recorded.</param>
/// <param name="PossibleTargets">Implementations/overrides the call may dispatch to at run time (receiver-narrowed).</param>
public sealed record MethodDependency(string Caller, string Callee, string Kind, string? Receiver, int Sites, IReadOnlyList<string> PossibleTargets);

/// <param name="Level">Project, Type or Method.</param>
/// <param name="Members">Members of the strongly connected component, ordinal order.</param>
public sealed record Cycle(string Level, IReadOnlyList<string> Members);

// ====================================================================== 3. API

public sealed record ApiReport(
    ScanHeader Header,
    IReadOnlyList<ControllerEntry> Controllers,
    IReadOnlyList<EndpointEntry> Endpoints,
    IReadOnlyList<ServiceEntry> Services,
    CoverageSection Coverage);

public sealed record ControllerEntry(
    string Id,
    string Name,
    string Project,
    bool IsApiController,
    IReadOnlyList<string> RouteTemplates,
    string RoleEvidence,
    IReadOnlyList<string> Endpoints,
    IReadOnlyList<string> ServicesUsed);

/// <param name="Source">AttributeRoute, ConventionalRoute or MinimalApi.</param>
/// <param name="Owner">Controller (or minimal-API handler type) of the handler.</param>
/// <param name="Traced">False when the handler's calls cannot be separated (lambda handlers); the reach lists are then empty.</param>
/// <param name="Services">Service classes reached through the handler's calls ("(possible)" when only through dispatch).</param>
/// <param name="Repositories">Repository classes reached, same notation.</param>
/// <param name="Tables">Tables/views reached, with access (needs a database in the scan).</param>
/// <param name="CalledByFrontend">Frontend methods calling it (CALLS_API); null when the scan has no frontend.</param>
public sealed record EndpointEntry(
    string Id,
    string HttpMethod,
    string Route,
    string Source,
    string Handler,
    string HandlerKind,
    string? Owner,
    bool Traced,
    IReadOnlyList<string> Services,
    IReadOnlyList<string> Repositories,
    IReadOnlyList<string> Tables,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? CalledByFrontend = null);

/// <param name="Kind">Class or Interface.</param>
/// <param name="BoundTo">For interfaces: DI implementations (with lifetime). For classes: the interfaces DI binds to it.</param>
public sealed record ServiceEntry(string Id, string Name, string Kind, string RoleEvidence, IReadOnlyList<string> BoundTo, IReadOnlyList<string> UsedBy);

// ====================================================================== 4. Database

public sealed record DatabaseReport(
    ScanHeader Header,
    IReadOnlyList<Count> Totals,
    IReadOnlyList<TableEntry> Tables,
    IReadOnlyList<ViewEntry> Views,
    IReadOnlyList<ModuleEntry> Procedures,
    IReadOnlyList<ModuleEntry> Functions,
    IReadOnlyList<ForeignKeyEntry> ForeignKeys,
    IReadOnlyList<EntityMapping> EntityMappings,
    IReadOnlyList<CodeAccess> CodeAccess,
    IReadOnlyList<string> UnreferencedByCode,
    CoverageSection Coverage);

public sealed record ColumnEntry(string Name, string DataType, bool Nullable, IReadOnlyList<string> Notes);

/// <param name="ReadBy">Modules and C# members reading the table.</param>
/// <param name="WrittenBy">Modules and C# members writing it, with the operation.</param>
public sealed record TableEntry(
    string Id,
    string Name,
    IReadOnlyList<string> PrimaryKey,
    IReadOnlyList<ColumnEntry> Columns,
    IReadOnlyList<string> ReadBy,
    IReadOnlyList<string> WrittenBy);

public sealed record ViewEntry(string Id, string Name, string Analyzability, IReadOnlyList<ColumnEntry> Columns, IReadOnlyList<string> Reads, IReadOnlyList<string> ReadBy);

/// <param name="Writes">e.g. <c>dbo.Orders (Insert)</c>.</param>
/// <param name="ExecutedBy">C# members that execute it, and procedures that call it.</param>
public sealed record ModuleEntry(
    string Id,
    string Name,
    string Analyzability,
    IReadOnlyList<string> Parameters,
    IReadOnlyList<string> Reads,
    IReadOnlyList<string> Writes,
    IReadOnlyList<string> Calls,
    IReadOnlyList<string> ExecutedBy);

public sealed record ForeignKeyEntry(string Name, string FromTable, string ToTable, IReadOnlyList<string> Columns, string? OnDelete, string? OnUpdate, IReadOnlyList<string> Notes);

public sealed record EntityMapping(string Entity, string Table, string Rule, string Confidence);

/// <param name="Access">READS, WRITES Insert, EXECUTES, ...</param>
public sealed record CodeAccess(string Member, string Object, string Access, string Technology, string Via, string Confidence);

// ====================================================================== 5. Impact

public sealed record ImpactReport(
    ScanHeader Header,
    ImpactTarget Target,
    int MaxDepth,
    IReadOnlyList<Count> Counts,
    IReadOnlyList<ImpactGroup> Groups,
    IReadOnlyList<string> Unknown,
    IReadOnlyList<string> Cycles,
    bool Truncated,
    CoverageSection Coverage);

public sealed record ImpactTarget(string Id, string Type, string Label);

public sealed record ImpactGroup(string NodeType, IReadOnlyList<ImpactEntry> Entries);

/// <param name="Path">Human-readable explanation: <c>A -CALLS-&gt; B &lt;-IMPLEMENTS- C</c>.</param>
public sealed record ImpactEntry(string Id, string Label, int Depth, ResultFlags Flags, IReadOnlyList<string> Details, string Path, IReadOnlyList<PathStep> Steps);

// ====================================================================== 6. Frontend

/// <param name="FrontendPath">The Angular workspace analyzed (from the scan record); null when none.</param>
/// <param name="Configuration">The build configuration whose URLs linked HTTP calls to endpoints.</param>
/// <param name="UnusedEndpoints">Backend endpoints no frontend code calls.</param>
public sealed record FrontendReport(
    ScanHeader Header,
    string? FrontendPath,
    string? Configuration,
    IReadOnlyList<FrontendAppEntry> Apps,
    IReadOnlyList<ScreenEntry> Screens,
    IReadOnlyList<ComponentEntry> Components,
    IReadOnlyList<ClientServiceEntry> Services,
    IReadOnlyList<HttpCallEntry> HttpCalls,
    IReadOnlyList<string> UnusedEndpoints,
    CoverageSection Coverage);

public sealed record FrontendAppEntry(string Id, string Name, string? Builder, string? Angular, string? DefaultConfiguration, IReadOnlyList<string> Configurations);

/// <summary>A route: what it shows and, down the stack, the backend endpoints and tables it reaches.</summary>
/// <param name="Shows">A component, <c>lazy X</c>, <c>redirect -> /path</c>, or <c>children only</c>.</param>
/// <param name="Endpoints">Endpoints reached through the components it shows (CALLS_API confidence in parentheses).</param>
/// <param name="Tables">Tables/views those endpoints reach, with access.</param>
public sealed record ScreenEntry(string Id, string Route, string Shows, IReadOnlyList<string> Guards, IReadOnlyList<string> Endpoints, IReadOnlyList<string> Tables);

/// <param name="Kind">Component, Directive or Pipe.</param>
/// <param name="Renders">Workspace components/directives its template uses, then library ones (with their package).</param>
/// <param name="ShownBy">Routes showing it, and components rendering it.</param>
public sealed record ComponentEntry(string Id, string Name, string Kind, string? Selector, string? Template, IReadOnlyList<string> Renders, IReadOnlyList<string> Injects, IReadOnlyList<string> ShownBy);

/// <param name="Calls">HTTP calls of its members: <c>getProducts: GET /api/Products -> GET /api/Products (high)</c>.</param>
public sealed record ClientServiceEntry(string Id, string Name, string? ProvidedIn, IReadOnlyList<string> Calls, IReadOnlyList<string> InjectedBy);

/// <param name="Status">Linked, Unmatched, MethodMismatch, Unresolved, NotLinked.</param>
public sealed record HttpCallEntry(string Caller, string? Method, string Url, string? Endpoint, string Status, string? Confidence, IReadOnlyList<string> Reasons, IReadOnlyList<int> Lines);
