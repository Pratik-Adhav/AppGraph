namespace AppGraph.Core.Graph;

/// <summary>Node type names as stored in the graph.</summary>
public static class NodeTypes
{
    public const string Project = "Project";
    public const string Package = "Package";
    public const string Namespace = "Namespace";
    public const string Class = "Class";
    public const string Interface = "Interface";
    public const string Controller = "Controller";
    public const string Service = "Service";
    public const string Repository = "Repository";
    public const string Method = "Method";
    public const string Endpoint = "Endpoint";
    public const string Table = "Table";
    public const string View = "View";
    public const string StoredProcedure = "StoredProcedure";
    public const string Function = "Function";
    public const string Column = "Column";

    // Frontend (Layer 7). Framework-neutral where possible; Angular concepts keep their names.
    public const string FrontendApp = "FrontendApp";
    public const string Component = "Component";
    public const string Directive = "Directive";
    public const string Pipe = "Pipe";
    public const string NgModule = "NgModule";
    public const string ClientService = "ClientService";
    public const string ClientRoute = "ClientRoute";
    public const string Variable = "Variable";
}

/// <summary>Edge type names as stored in the graph.</summary>
public static class EdgeTypes
{
    public const string Contains = "CONTAINS";
    public const string DependsOn = "DEPENDS_ON";
    public const string References = "REFERENCES";
    public const string Inherits = "INHERITS";
    public const string Implements = "IMPLEMENTS";
    public const string Overrides = "OVERRIDES";
    public const string Calls = "CALLS";
    public const string Uses = "USES";
    public const string BindsTo = "BINDS_TO";
    public const string Exposes = "EXPOSES";
    public const string Reads = "READS";
    public const string Writes = "WRITES";
    public const string Executes = "EXECUTES";
    public const string MapsTo = "MAPS_TO";

    // Frontend (Layer 7)
    public const string Injects = "INJECTS";
    public const string Renders = "RENDERS";
    public const string RoutesTo = "ROUTES_TO";
    public const string Navigates = "NAVIGATES";
    public const string Bootstraps = "BOOTSTRAPS";
    public const string CallsApi = "CALLS_API";
}

/// <summary>Edge confidence. high: compiler/catalog facts; medium: a framework convention that runtime configuration could override; low: naming convention.</summary>
public static class Confidence
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";
}
