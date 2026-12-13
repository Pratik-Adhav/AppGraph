namespace AppGraph.Core.Diagnostics;

/// <summary>Stable diagnostic codes. Never renumber; only add.</summary>
public static class DiagnosticCodes
{
    // Solution level
    public const string SolutionParseFailed = "DISC002";

    // Skipped (unsupported / unreadable) projects
    public const string ProjectFileNotFound = "DISC010";
    public const string LegacyProjectUnsupported = "DISC011";
    public const string SharedProjectUnsupported = "DISC012";
    public const string SqlProjectUnsupported = "DISC013";
    public const string ProjectTypeUnsupported = "DISC014";
    public const string WebSiteProjectUnsupported = "DISC015";
    public const string ProjectFileInvalid = "DISC016";

    // Evaluation
    public const string EvaluationFailed = "DISC020";
    public const string NoTargetFramework = "DISC021";
    public const string PackageVersionMissing = "DISC022";
    public const string ProjectReferenceFileNotFound = "DISC023";
    public const string ProjectReferenceNotInSolution = "DISC024";
    public const string ProjectNotRestored = "DISC025";
    public const string KindUnknown = "DISC026";
    public const string EvaluationWarning = "DISC027";

    // MSBuildWorkspace
    public const string WorkspaceFailure = "DISC030";
    public const string WorkspaceWarning = "DISC031";
    public const string ProjectNotLoadedByWorkspace = "DISC032";
    public const string TargetFrameworkNotMapped = "DISC033";
    /// <summary>MSBuild reported a failure while loading, but the project loaded with its documents (e.g. NuGet audit warnings).</summary>
    public const string WorkspaceFailureProjectLoaded = "DISC034";

    // Code analysis (Layer 2)
    public const string CompilerError = "CODE001";
    public const string UnresolvedTypeReference = "CODE002";
    public const string TypeShapeDiffersAcrossTargets = "CODE003";
    public const string EdgeTargetNotInInventory = "CODE004";
    public const string ProjectNotAnalyzed = "CODE005";
    public const string AmbiguousAssemblyName = "CODE006";
    public const string CompilationUnavailable = "CODE007";
    public const string UnsupportedTypeKind = "CODE008";
    public const string DuplicateId = "CODE009";
    public const string GeneratedCodeExcluded = "CODE010";

    // Relationships (Layer 2c)
    public const string DynamicCall = "REL001";
    public const string DelegateCall = "REL002";
    public const string ReflectionCall = "REL003";
    public const string DiRegistrationUnresolved = "REL004";
    public const string InvalidOperation = "REL005";
    public const string FunctionPointerCall = "REL006";

    // API surface (Layer 2d)
    public const string RouteNotConstant = "API001";
    public const string ConventionalRouteNotExpanded = "API002";
    public const string DuplicateEndpoint = "API003";
    public const string ActionNotRoutable = "API004";
    public const string RouteGroupPrefixUnresolved = "API005";
    public const string HttpMethodUnknown = "API006";

    // Database (Layer 3)
    public const string DatabaseConnectionFailed = "DB001";
    public const string DatabaseQueryFailed = "DB002";
    public const string ModuleDefinitionUnavailable = "DB003";
    public const string SystemNamedConstraint = "DB004";
    public const string UnresolvedDependency = "DB005";

    // SQL module analysis (Layer 3b)
    public const string SqlParseFailed = "SQL001";
    public const string DynamicSql = "SQL002";
    public const string SqlObjectUnresolved = "SQL003";
    public const string SqlColumnUnresolved = "SQL004";
    public const string SqlSchemaAssumed = "SQL005";
    public const string DependencyDisagreement = "SQL006";
    public const string SqlColumnAmbiguous = "SQL007";

    // Code ↔ database links (Layer 3c)
    public const string SqlNotConstant = "LINK001";
    public const string CommandNotTraceable = "LINK002";
    public const string LinkTargetUnresolved = "LINK003";
    public const string CommandConfigurationAmbiguous = "LINK004";
    public const string EntityTableUnresolved = "LINK005";
    public const string LinkSqlIssue = "LINK006";

    // Frontend (Layer 7). FE0xx: the .NET bridge; FE1xx: reported by tools/appgraph-ts.
    public const string NodeUnavailable = "FE001";
    public const string FrontendToolNotInstalled = "FE002";
    public const string FrontendToolFailed = "FE003";
    public const string FrontendContractInvalid = "FE004";
    public const string FrontendWorkspaceMissing = "FE100";
    public const string AngularJsonMissing = "FE101";
    public const string WorkspaceJsonInvalid = "FE102";
    public const string FrontendDependenciesMissing = "FE103";
    public const string TypeScriptVersionDiffers = "FE104";
    public const string FileReplacementInvalid = "FE105";
    public const string TsConfigMissing = "FE106";
    public const string PackageJsonMissing = "FE107";
    public const string ProjectTypeMissing = "FE108";
    public const string BuildTargetMissing = "FE109";
    public const string TsConfigUnreadable = "FE110";
    public const string TsConfigInvalid = "FE111";
    public const string TypeScriptSyntaxError = "FE112";
    public const string NoFrontendProjects = "FE113";
    public const string DefaultConfigurationUnknown = "FE114";
    public const string AngularMetadataNotLiteral = "FE120";
    public const string AngularAssetMissing = "FE121";
    public const string StandaloneUnknown = "FE122";
    public const string AngularMetadataNotAnalyzable = "FE123";
    public const string AngularClassNotTopLevel = "FE124";
    public const string AngularDecoratorsWithoutTypes = "FE125";
    public const string ComponentTemplateInvalid = "FE126";
    public const string RouteConfigNotAnalyzable = "FE130";
    public const string RoutesNotMounted = "FE131";
    public const string LazyRouteTargetMissing = "FE132";
    public const string CallsUnresolved = "FE133";
    public const string NavigationNotStatic = "FE134";
    public const string NavigationUnmatched = "FE135";
    public const string RedirectNotEvaluated = "FE136";
    public const string InjectionTokenUnknown = "FE137";
    public const string TemplateParseError = "FE140";
    public const string TemplateUnknownElement = "FE141";
    public const string TemplateUnknownPipe = "FE142";
    public const string RouterLinkWithoutDirective = "FE143";
    public const string ComponentNotDeclared = "FE144";
    public const string TemplateScopeIncomplete = "FE145";
    public const string HttpUrlNotStatic = "FE150";
    public const string HttpCallUnmatched = "FE151";
    public const string HttpUrlRewritten = "FE152";
    public const string FetchNotLinked = "FE153";
    public const string HttpLinkDiffersByConfiguration = "FE154";
    public const string HttpMethodNotStatic = "FE155";
    public const string FrontendConfigurationMissing = "FE156";

    // Graph (Layer 4)
    public const string DuplicateNode = "GRAPH001";
    public const string DanglingEdge = "GRAPH002";
    public const string DuplicateEdge = "GRAPH003";
}
