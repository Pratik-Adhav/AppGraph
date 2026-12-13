using System.Text;
using AppGraph.Core.Api;
using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Relationships;
using AppGraph.Discovery;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// Layer 2d: controllers, endpoints (attribute-routed, conventional, minimal API), EXPOSES edges, and type roles.
/// </summary>
/// <remarks>
/// <para><b>Controllers</b> (mirrors ASP.NET Core's ControllerFeatureProvider): public, non-abstract, non-generic class without
/// [NonController], that derives from ControllerBase (High), or has [ApiController]/[Controller] on itself, a base class or the
/// assembly (High), or whose name ends with "Controller" (POCO controller; Low).</para>
/// <para><b>Actions</b> (mirrors DefaultApplicationModelProvider): public instance non-generic non-abstract ordinary methods declared
/// in the controller or a solution base class; excluded: [NonAction], overrides of System.Object members, IDisposable.Dispose.
/// Action name: [ActionName], else the method name without an "Async" suffix (SuppressAsyncSuffixInActionNames defaults to true).</para>
/// <para><b>Selectors</b>: each [Route], [HttpX("template")] and [AcceptVerbs(Route = ...)] is one route. Template-less [HttpX] verbs
/// attach to [Route] routes; if there is no [Route], they form a route without template (controller route / conventional).
/// No verb = ANY. Templates are combined and tokenized with ASP.NET's AttributeRouteModel. Route attributes on base classes and
/// overridden methods are inherited (they are Inherited=true, AllowMultiple=true in ASP.NET).</para>
/// <para><b>Conventional routes</b> apply only to actions without attribute routes. A route without {area} applies only to
/// controllers without [Area]; one with {area} only to controllers with an area; MapAreaControllerRoute only to that area.
/// Patterns are parsed with RoutePatternFactory; {controller}/{action}/{area} become literals. Shorter URLs implied by defaults
/// (e.g. /Status for Index) are not listed separately.</para>
/// <para><b>Minimal APIs</b>: Map, MapGet/Post/Put/Delete/Patch, MapMethods on EndpointRouteBuilderExtensions, with MapGroup
/// prefixes resolved through direct chains and locals initialized from MapGroup.</para>
/// <para><b>Roles</b>, first match wins. Classes: (1) controller rules above; (1b) Repository if it derives directly from EF Core's
/// DbContext; (2) Repository if it calls a query-execution API
/// (Dapper, Microsoft.EntityFrameworkCore*, DbCommand/IDbCommand/SqlCommand.Execute*); (3) Repository if its solution base class
/// is a Repository; (4) Service if registered in DI as an implementation; (5) name ends with "Repository"/"Service" (Low).
/// Interfaces: (1) DI service type → role of its bound implementation; (2) every solution class implementing it has the same
/// role → that role; (3) name convention (Low). Confidence of derived roles is the weakest evidence used.</para>
/// </remarks>
public static class ApiSurfaceBuilder
{
    public static Task<ApiSurface> BuildAsync(LoadedSolution solution, CodeAnalysisResult analysis, CancellationToken cancellationToken = default)
        => BuildAsync(solution.SolutionDirectory, solution.Projects, analysis, cancellationToken);

    internal static async Task<ApiSurface> BuildAsync(
        string solutionDirectory, IReadOnlyList<LoadedProject> projects, CodeAnalysisResult analysis, CancellationToken cancellationToken)
    {
        var state = new State(solutionDirectory, analysis);
        foreach (var project in projects)
        foreach (var target in project.Targets)
            state.AssemblyToProject.TryAdd(target.Project.AssemblyName, project.ProjectId);

        // Pass 1: Map* calls (minimal APIs, conventional routes). Conventional routes must be known before controllers.
        var compilations = new List<(LoadedProject Project, LoadedTarget Target, Compilation Compilation)>();
        foreach (var project in projects.OrderBy(p => p.ProjectId, StringComparer.Ordinal))
        foreach (var target in project.Targets)
        {
            var compilation = await target.Project.GetCompilationAsync(cancellationToken);
            if (compilation is null)
                continue; // already reported by code analysis (CODE007)
            compilations.Add((project, target, compilation));
            ScanInvocations(state, project, target, compilation, cancellationToken);
        }

        // Pass 2: controllers and their actions.
        foreach (var (project, target, compilation) in compilations)
            AnalyzeControllers(state, project, target, compilation);

        return state.ToSurface(ClassifyRoles(state));
    }

    // ================================================================== pass 1: Map* invocations

    private static void ScanInvocations(State state, LoadedProject project, LoadedTarget target, Compilation compilation, CancellationToken ct)
    {
        var detector = new GeneratedCodeDetector(target.Project, project.NonSourceRoots);
        foreach (var tree in compilation.SyntaxTrees)
        {
            if (detector.ClassifyTree(tree, ct) is not null)
                continue;

            var model = compilation.GetSemanticModel(tree);
            foreach (var syntax in tree.GetRoot(ct).DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetOperation(syntax, ct) is not IInvocationOperation invocation)
                    continue;

                var method = (invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod).OriginalDefinition;
                var ctx = new InvocationContext(state, project, target, compilation, model, invocation, ct);
                if (TypeIds.IsType(method.ContainingType, "Microsoft.AspNetCore.Builder", "EndpointRouteBuilderExtensions"))
                    TryMinimalApi(ctx, method.Name);
                else if (TypeIds.IsType(method.ContainingType, "Microsoft.AspNetCore.Builder", "ControllerEndpointRouteBuilderExtensions"))
                    TryConventionalRoute(ctx, method.Name);
            }
        }
    }

    private sealed record InvocationContext(
        State State, LoadedProject Project, LoadedTarget Target, Compilation Compilation, SemanticModel Model,
        IInvocationOperation Invocation, CancellationToken CancellationToken)
    {
        public IOperation? Argument(string parameterName)
            => Invocation.Arguments.FirstOrDefault(a => a.Parameter?.Name == parameterName)?.Value;

        public SourceLocation Location => State.Location(Invocation.Syntax);

        public string EnclosingMemberId => State.EnclosingMemberId(Model, Invocation.Syntax.SpanStart, Project.ProjectId);
    }

    private static readonly Dictionary<string, string> MinimalVerbs = new(StringComparer.Ordinal)
    {
        ["MapGet"] = "GET",
        ["MapPost"] = "POST",
        ["MapPut"] = "PUT",
        ["MapDelete"] = "DELETE",
        ["MapPatch"] = "PATCH",
        ["Map"] = "ANY",
    };

    private static void TryMinimalApi(InvocationContext ctx, string methodName)
    {
        List<string> verbs;
        if (MinimalVerbs.TryGetValue(methodName, out var verb))
        {
            verbs = [verb];
        }
        else if (methodName == "MapMethods")
        {
            var methods = ConstantStrings(ctx.Argument("httpMethods"));
            if (methods is null)
            {
                ctx.State.Diagnostic(DiagnosticCodes.HttpMethodUnknown,
                    "MapMethods with HTTP methods that are not compile-time constants; endpoint not recorded.", ctx.Project.ProjectId, ctx.Location);
                return;
            }
            verbs = methods.Select(m => m.ToUpperInvariant()).ToList();
        }
        else
        {
            return; // MapGroup (handled as a prefix), MapFallback, MapHub, ... are not endpoint verbs here
        }

        var patternOperation = ctx.Argument("pattern");
        if (patternOperation is null || Unwrap(patternOperation).ConstantValue is not { HasValue: true, Value: string pattern })
        {
            ctx.State.Diagnostic(DiagnosticCodes.RouteNotConstant,
                $"{methodName} with a route pattern that is not a compile-time string; endpoint not recorded.", ctx.Project.ProjectId, ctx.Location);
            return;
        }

        var receiver = ctx.Invocation.Arguments.FirstOrDefault()?.Value;
        var prefix = "";
        var unresolved = false;
        if (receiver is not null)
            prefix = GroupPrefix(ctx, receiver, out unresolved, depth: 0) ?? "";
        if (unresolved)
        {
            ctx.State.Diagnostic(DiagnosticCodes.RouteGroupPrefixUnresolved,
                $"{methodName}(\"{pattern}\") is called on a route group whose prefix cannot be determined statically; route recorded without the group prefix.",
                ctx.Project.ProjectId, ctx.Location);
        }

        var route = JoinMinimal(prefix, pattern);
        var (handlerKind, fromId) = ResolveHandler(ctx, ctx.Argument("handler") ?? ctx.Argument("requestDelegate"));
        foreach (var v in verbs)
            ctx.State.AddEndpoint(v, route, fromId, EndpointSource.MinimalApi, handlerKind, null, null, ctx.Location, ctx.Target.TargetFramework, ctx.Project.ProjectId);
    }

    /// <summary>Prefix contributed by MapGroup calls on the receiver chain ("" when the receiver is not a group).</summary>
    private static string? GroupPrefix(InvocationContext ctx, IOperation receiver, out bool unresolved, int depth)
    {
        unresolved = false;
        if (depth > 16)
        {
            unresolved = true;
            return "";
        }

        var value = Unwrap(receiver);
        if (value is IInvocationOperation { } group
            && (group.TargetMethod.ReducedFrom ?? group.TargetMethod).OriginalDefinition is { Name: "MapGroup" } mapGroup
            && TypeIds.IsType(mapGroup.ContainingType, "Microsoft.AspNetCore.Builder", "EndpointRouteBuilderExtensions"))
        {
            var prefixArgument = group.Arguments.FirstOrDefault(a => a.Parameter?.Name == "prefix")?.Value;
            if (prefixArgument is null || Unwrap(prefixArgument).ConstantValue is not { HasValue: true, Value: string prefix })
            {
                unresolved = true;
                return "";
            }
            var parent = GroupPrefix(ctx, group.Arguments[0].Value, out unresolved, depth + 1) ?? "";
            return JoinMinimal(parent, prefix);
        }

        if (value is ILocalReferenceOperation local
            && local.Local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ctx.CancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } initializer })
        {
            var model = ctx.Compilation.GetSemanticModel(initializer.SyntaxTree);
            if (model.GetOperation(initializer, ctx.CancellationToken) is { } initialization)
                return GroupPrefix(ctx, initialization, out unresolved, depth + 1);
        }

        // A RouteGroupBuilder we cannot trace (parameter, field, reassigned local, ...).
        unresolved = value.Type is INamedTypeSymbol t && TypeIds.IsType(t, "Microsoft.AspNetCore.Routing", "RouteGroupBuilder");
        return "";
    }

    private static string JoinMinimal(string prefix, string pattern)
    {
        var left = prefix.Trim('/');
        var right = pattern.Trim('/');
        var joined = left.Length == 0 ? right : right.Length == 0 ? left : left + "/" + right;
        return "/" + joined;
    }

    private static (HandlerKind Kind, string FromId) ResolveHandler(InvocationContext ctx, IOperation? handler)
    {
        var registeringMember = ctx.EnclosingMemberId;
        if (handler is null)
            return (HandlerKind.Unresolved, registeringMember);

        var value = Unwrap(handler);
        if (value is IDelegateCreationOperation creation)
            value = creation.Target;

        return value switch
        {
            IMethodReferenceOperation reference when ctx.State.MemberId(reference.Method) is { } id => (HandlerKind.Method, id),
            IAnonymousFunctionOperation => (HandlerKind.Lambda, registeringMember),
            _ => (HandlerKind.Unresolved, registeringMember),
        };
    }

    private static void TryConventionalRoute(InvocationContext ctx, string methodName)
    {
        string? name, pattern, area = null;
        switch (methodName)
        {
            case "MapDefaultControllerRoute":
                (name, pattern) = ("default", "{controller=Home}/{action=Index}/{id?}"); // ASP.NET's documented default
                break;
            case "MapControllerRoute":
                name = ConstantString(ctx.Argument("name"));
                pattern = ConstantString(ctx.Argument("pattern"));
                break;
            case "MapAreaControllerRoute":
                name = ConstantString(ctx.Argument("name"));
                pattern = ConstantString(ctx.Argument("pattern"));
                area = ConstantString(ctx.Argument("areaName"));
                if (area is null)
                    pattern = null;
                break;
            default:
                return; // MapControllers (attribute routes only), MapFallbackToController, ...
        }

        if (name is null || pattern is null)
        {
            ctx.State.Diagnostic(DiagnosticCodes.RouteNotConstant,
                $"{methodName} with a name/pattern/area that is not a compile-time string; route not recorded.", ctx.Project.ProjectId, ctx.Location);
            return;
        }

        ctx.State.ConventionalRoutes.TryAdd((name, pattern, area), new ConventionalRoute(name, pattern, area, ctx.EnclosingMemberId, ctx.Location));
    }

    // ================================================================== pass 2: controllers

    private static void AnalyzeControllers(State state, LoadedProject project, LoadedTarget target, Compilation compilation)
    {
        var assemblyIsApiController = compilation.Assembly.GetAttributes().Any(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "ApiControllerAttribute"));

        foreach (var typeNode in state.Analysis.Code.Types.Where(t => t.ProjectId == project.ProjectId && t.Kind == Core.Code.TypeKind.Class))
        {
            if (typeNode.MetadataName.Contains('@'))
                continue; // file-local: never public, cannot be a controller

            var type = compilation.Assembly.GetTypeByMetadataName(typeNode.MetadataName);
            if (type is null || DetectController(type, assemblyIsApiController) is not { } detection)
                continue;

            var name = type.Name.EndsWith("Controller", StringComparison.Ordinal) && type.Name.Length > "Controller".Length
                ? type.Name[..^"Controller".Length]
                : type.Name;
            var area = InheritedAttributes(type).Where(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "AreaAttribute"))
                .Select(a => a.ConstructorArguments.FirstOrDefault().Value as string).FirstOrDefault(v => v is not null);
            var isApi = assemblyIsApiController || InheritedAttributes(type).Any(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "ApiControllerAttribute"));
            var routes = InheritedAttributes(type).Where(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "RouteAttribute"))
                .Select(a => a.ConstructorArguments.FirstOrDefault().Value as string ?? "").Distinct().ToList();

            var controller = new ControllerNode(typeNode.Id, name, area, isApi, routes, detection.Detection, detection.Confidence);
            state.Controllers.TryAdd(controller.TypeId, controller);

            foreach (var action in Actions(type))
                AnalyzeAction(state, project, target, controller, action);
        }
    }

    private static (ControllerDetection Detection, Confidence Confidence)? DetectController(INamedTypeSymbol type, bool assemblyIsApiController)
    {
        if (type.TypeKind != Microsoft.CodeAnalysis.TypeKind.Class || type.IsAbstract || type.IsStatic || !IsPubliclyVisible(type)
            || type.IsGenericType || ContainingTypes(type).Any(t => t.IsGenericType))
            return null;

        var attributes = InheritedAttributes(type).ToList();
        if (attributes.Any(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "NonControllerAttribute")))
            return null;

        for (var b = type.BaseType; b is not null; b = b.BaseType)
        {
            if (TypeIds.IsType(b, "Microsoft.AspNetCore.Mvc", "ControllerBase"))
                return (ControllerDetection.BaseType, Confidence.High);
        }

        if (assemblyIsApiController || attributes.Any(a => a.AttributeClass is { } c && DerivesFrom(c, "Microsoft.AspNetCore.Mvc", "ControllerAttribute")))
            return (ControllerDetection.Attribute, Confidence.High);

        return type.Name.EndsWith("Controller", StringComparison.Ordinal) ? (ControllerDetection.NameConvention, Confidence.Low) : null;
    }

    /// <summary>Public instance action methods of the controller and its solution base classes (most-derived declaration wins).</summary>
    private static IEnumerable<IMethodSymbol> Actions(INamedTypeSymbol controller)
    {
        var overridden = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        for (var type = controller; type is not null && type.DeclaringSyntaxReferences.Length > 0; type = type.BaseType)
        {
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (overridden.Contains(method))
                    continue;
                for (var o = method.OverriddenMethod; o is not null; o = o.OverriddenMethod)
                    overridden.Add(o.OriginalDefinition);

                if (method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsAbstract: false, IsGenericMethod: false }
                    && !OverrideChain(method).Any(m => m.GetAttributes().Any(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "NonActionAttribute")))
                    && !IsObjectOverride(method)
                    && !IsDisposeImplementation(method))
                    yield return method;
            }
        }
    }

    private sealed record Selector(string? Template, IReadOnlyList<string> Verbs, bool FromRouteAttribute);

    private static void AnalyzeAction(State state, LoadedProject project, LoadedTarget target, ControllerNode controller, IMethodSymbol action)
    {
        var actionId = state.MemberId(action);
        if (actionId is null)
            return;

        var attributes = OverrideChain(action).SelectMany(m => m.GetAttributes()).ToList();
        var actionName = attributes.Where(a => IsAttribute(a, "Microsoft.AspNetCore.Mvc", "ActionNameAttribute"))
                             .Select(a => a.ConstructorArguments.FirstOrDefault().Value as string).FirstOrDefault(v => v is not null)
                         ?? (action.Name.EndsWith("Async", StringComparison.Ordinal) && action.Name.Length > "Async".Length
                             ? action.Name[..^"Async".Length]
                             : action.Name);

        var location = state.Location(action.DeclaringSyntaxReferences[0].GetSyntax());
        var selectors = Selectors(state, project, attributes, location);

        var tokens = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["controller"] = controller.Name, ["action"] = actionName };
        if (controller.Area is not null)
            tokens["area"] = controller.Area;

        var attributeRouted = controller.RouteTemplates.Count > 0 || selectors.Any(s => s.Template is not null);
        var routedAnywhere = false;

        foreach (var selector in selectors)
        {
            if (attributeRouted && (selector.Template is not null || controller.RouteTemplates.Count > 0))
            {
                var prefixes = controller.RouteTemplates.Count > 0 ? controller.RouteTemplates.Cast<string?>() : [null];
                foreach (var prefix in prefixes)
                {
                    var combined = AttributeRouteModel.CombineTemplates(prefix, selector.Template) ?? "";
                    string replaced;
                    try
                    {
                        replaced = AttributeRouteModel.ReplaceTokens(combined, tokens) ?? "";
                    }
                    catch (InvalidOperationException ex)
                    {
                        state.Diagnostic(DiagnosticCodes.RouteNotConstant,
                            $"Route template '{combined}' of '{actionId}' has an unknown token: {ex.Message}", project.ProjectId, location);
                        continue;
                    }

                    foreach (var verb in selector.Verbs)
                        state.AddEndpoint(verb, "/" + replaced, actionId, EndpointSource.AttributeRoute, HandlerKind.Method,
                            controller.TypeId, null, location, target.TargetFramework, project.ProjectId);
                    routedAnywhere = true;
                }
            }
            else
            {
                if (controller.IsApiController)
                {
                    state.Diagnostic(DiagnosticCodes.ActionNotRoutable,
                        $"Action '{actionId}' of an [ApiController] has no attribute route (ASP.NET rejects this at startup).", project.ProjectId, location);
                    continue;
                }

                foreach (var route in state.ConventionalRoutes.Values.OrderBy(r => r.Name, StringComparer.Ordinal))
                {
                    var template = ExpandConventional(state, project, route, controller, actionName, location);
                    if (template is null)
                        continue;
                    foreach (var verb in selector.Verbs)
                        state.AddEndpoint(verb, "/" + template, actionId, EndpointSource.ConventionalRoute, HandlerKind.Method,
                            controller.TypeId, route.Name, location, target.TargetFramework, project.ProjectId);
                    routedAnywhere = true;
                }
            }
        }

        if (!routedAnywhere && !controller.IsApiController)
        {
            state.Diagnostic(DiagnosticCodes.ActionNotRoutable,
                $"Action '{actionId}' has no attribute route and no conventional route applies to it.", project.ProjectId, location);
        }
    }

    /// <summary>Route selectors from an action's attributes (see the class remarks for the rules).</summary>
    private static List<Selector> Selectors(State state, LoadedProject project, List<AttributeData> attributes, SourceLocation location)
    {
        var routed = new List<Selector>();
        var templateLessVerbs = new List<string>();

        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is not { } attributeClass)
                continue;

            if (IsAttribute(attribute, "Microsoft.AspNetCore.Mvc", "RouteAttribute"))
            {
                routed.Add(new Selector(attribute.ConstructorArguments.FirstOrDefault().Value as string ?? "", [], true));
            }
            else if (IsAttribute(attribute, "Microsoft.AspNetCore.Mvc", "AcceptVerbsAttribute"))
            {
                var verbs = attribute.ConstructorArguments
                    .SelectMany(a => a.Kind == TypedConstantKind.Array ? a.Values : [a])
                    .Select(v => (v.Value as string)?.ToUpperInvariant())
                    .OfType<string>()
                    .ToList();
                var route = attribute.NamedArguments.FirstOrDefault(n => n.Key == "Route").Value.Value as string;
                if (route is null)
                    templateLessVerbs.AddRange(verbs);
                else
                    routed.Add(new Selector(route, verbs, false));
            }
            else if (DerivesFrom(attributeClass, "Microsoft.AspNetCore.Mvc.Routing", "HttpMethodAttribute"))
            {
                if (KnownVerb(attributeClass) is not { } verb)
                {
                    state.Diagnostic(DiagnosticCodes.HttpMethodUnknown,
                        $"Custom HTTP method attribute '{attributeClass.ToDisplayString()}': its verbs cannot be read statically; treated as ANY.",
                        project.ProjectId, location);
                    verb = "ANY";
                }

                var template = attribute.ConstructorArguments.FirstOrDefault(a => a.Type?.SpecialType == SpecialType.System_String).Value as string;
                if (template is null)
                    templateLessVerbs.Add(verb);
                else
                    routed.Add(new Selector(template, [verb], false));
            }
        }

        var extraVerbs = templateLessVerbs.Distinct().ToList();
        if (routed.Count == 0)
            return [new Selector(null, extraVerbs.Count > 0 ? extraVerbs : ["ANY"], false)];

        var selectors = routed
            .Select(s => s.FromRouteAttribute ? s with { Verbs = extraVerbs.Count > 0 ? extraVerbs : ["ANY"] } : s)
            .ToList();
        if (!routed.Any(s => s.FromRouteAttribute) && extraVerbs.Count > 0)
            selectors.Add(new Selector(null, extraVerbs, false));
        return selectors;
    }

    private static string? KnownVerb(INamedTypeSymbol attributeClass)
    {
        if (TypeIds.NamespaceName(attributeClass.ContainingNamespace) != "Microsoft.AspNetCore.Mvc")
            return null;
        return attributeClass.Name switch
        {
            "HttpGetAttribute" => "GET",
            "HttpPostAttribute" => "POST",
            "HttpPutAttribute" => "PUT",
            "HttpDeleteAttribute" => "DELETE",
            "HttpPatchAttribute" => "PATCH",
            "HttpHeadAttribute" => "HEAD",
            "HttpOptionsAttribute" => "OPTIONS",
            _ => null,
        };
    }

    /// <summary>
    /// Expands a conventional pattern for one controller action, using ASP.NET's route-pattern parser. Returns null when the
    /// route does not apply (area mismatch, or the pattern cannot address the controller/action).
    /// </summary>
    private static string? ExpandConventional(State state, LoadedProject project, ConventionalRoute route, ControllerNode controller, string action, SourceLocation location)
    {
        RoutePattern pattern;
        try
        {
            pattern = RoutePatternFactory.Parse(route.Pattern);
        }
        catch (RoutePatternException ex)
        {
            state.Diagnostic(DiagnosticCodes.ConventionalRouteNotExpanded,
                $"Conventional route '{route.Name}' pattern '{route.Pattern}' is invalid: {ex.Message}", project.ProjectId, route.Location);
            return null;
        }

        var hasArea = pattern.GetParameter("area") is not null || route.Area is not null;
        if (hasArea != (controller.Area is not null))
            return null;
        if (route.Area is not null && !string.Equals(route.Area, controller.Area, StringComparison.OrdinalIgnoreCase))
            return null;
        if (pattern.GetParameter("controller") is null || pattern.GetParameter("action") is null)
        {
            state.Diagnostic(DiagnosticCodes.ConventionalRouteNotExpanded,
                $"Conventional route '{route.Name}' ('{route.Pattern}') does not contain both {{controller}} and {{action}}; selecting controllers through defaults is not supported.",
                project.ProjectId, route.Location);
            return null;
        }

        var literals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["controller"] = controller.Name, ["action"] = action };
        if (controller.Area is not null)
            literals["area"] = controller.Area;

        var segments = new List<string>();
        foreach (var segment in pattern.PathSegments)
        {
            var text = new StringBuilder();
            foreach (var part in segment.Parts)
            {
                switch (part)
                {
                    case RoutePatternLiteralPart literal:
                        text.Append(literal.Content);
                        break;
                    case RoutePatternSeparatorPart separator:
                        text.Append(separator.Content);
                        break;
                    case RoutePatternParameterPart parameter when literals.TryGetValue(parameter.Name, out var value):
                        text.Append(value);
                        break;
                    case RoutePatternParameterPart parameter:
                        text.Append(ParameterText(parameter));
                        break;
                }
            }
            segments.Add(text.ToString());
        }

        return string.Join('/', segments);
    }

    /// <summary>Re-renders a route parameter as written: {*name:constraint=default?}.</summary>
    private static string ParameterText(RoutePatternParameterPart p)
    {
        var text = new StringBuilder("{");
        if (p.IsCatchAll)
            text.Append(p.EncodeSlashes ? "*" : "**");
        text.Append(p.Name);
        foreach (var policy in p.ParameterPolicies)
            text.Append(':').Append(policy.Content);
        if (p.Default is not null)
            text.Append('=').Append(p.Default);
        if (p.IsOptional)
            text.Append('?');
        return text.Append('}').ToString();
    }

    // ================================================================== roles

    private static readonly string[] CommandExecutionPrefixes =
    [
        "M:System.Data.IDbCommand.Execute",
        "M:System.Data.Common.DbCommand.Execute",
        "M:Microsoft.Data.SqlClient.SqlCommand.Execute",
        "M:System.Data.SqlClient.SqlCommand.Execute",
    ];

    private static List<TypeRole> ClassifyRoles(State state)
    {
        var code = state.Analysis.Code;
        var relationships = state.Analysis.Relationships;
        var types = code.Types.ToDictionary(t => t.Id, StringComparer.Ordinal);
        var memberType = code.Members.ToDictionary(m => m.Id, m => m.ContainingTypeId, StringComparer.Ordinal);
        var roles = new Dictionary<string, TypeRole>(StringComparer.Ordinal);

        // Controllers.
        foreach (var c in state.Controllers.Values)
        {
            var rule = c.DetectedBy switch
            {
                ControllerDetection.BaseType => RoleRule.ControllerBaseType,
                ControllerDetection.Attribute => RoleRule.ControllerAttribute,
                _ => RoleRule.ControllerNameConvention,
            };
            var evidence = c.DetectedBy switch
            {
                ControllerDetection.BaseType => "derives from Microsoft.AspNetCore.Mvc.ControllerBase",
                ControllerDetection.Attribute => "has [ApiController]/[Controller]",
                _ => "public class named *Controller (POCO controller convention)",
            };
            roles[c.TypeId] = new TypeRole(c.TypeId, Role.Controller, c.Confidence, rule, evidence);
        }

        // Repository: EF Core DbContext (the data-access unit itself).
        foreach (var context in code.Types.Where(t => t.Kind == Core.Code.TypeKind.Class && !roles.ContainsKey(t.Id)))
        {
            var isContext = code.ExternalReferences.Any(x => x.FromTypeId == context.Id && x.Kind == TypeRelationKind.BaseType
                                                             && x.MetadataName == "Microsoft.EntityFrameworkCore.DbContext");
            if (isContext)
                roles[context.Id] = new TypeRole(context.Id, Role.Repository, Confidence.High, RoleRule.DbContextBaseType, "derives from Microsoft.EntityFrameworkCore.DbContext");
        }

        // Repository: direct data-access calls.
        foreach (var call in relationships.Calls.Where(c => c.TargetKind == CallTargetKind.External && IsDataAccess(c)))
        {
            var typeId = call.CallerKind == CallerKind.TypeInitializer ? call.CallerId : memberType.GetValueOrDefault(call.CallerId);
            if (typeId is null || roles.ContainsKey(typeId) || !types.TryGetValue(typeId, out var t) || t.Kind != Core.Code.TypeKind.Class)
                continue;
            roles[typeId] = new TypeRole(typeId, Role.Repository, Confidence.High, RoleRule.DataAccessCalls,
                $"calls {call.TargetAssembly} ({call.TargetDocumentationId})");
        }

        // Repository: solution base class is a Repository (repeat until stable for deeper hierarchies).
        var baseOf = relationships.TypeRelationships.Where(r => r.Kind == TypeRelationshipKind.Inherits && types.GetValueOrDefault(r.FromTypeId)?.Kind == Core.Code.TypeKind.Class)
            .ToDictionary(r => r.FromTypeId, r => r.ToTypeId, StringComparer.Ordinal);
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var (derived, baseType) in baseOf)
            {
                if (!roles.ContainsKey(derived) && roles.GetValueOrDefault(baseType) is { Role: Role.Repository } baseRole)
                {
                    roles[derived] = new TypeRole(derived, Role.Repository, baseRole.Confidence, RoleRule.RepositoryBaseClass, $"derives from repository {baseType}");
                    changed = true;
                }
            }
        }

        // Service: DI implementation.
        foreach (var binding in relationships.DiBindings.Where(b => b.Implementation?.TypeId is not null))
        {
            var typeId = binding.Implementation!.TypeId!;
            if (roles.ContainsKey(typeId) || types.GetValueOrDefault(typeId)?.Kind != Core.Code.TypeKind.Class)
                continue;
            roles[typeId] = new TypeRole(typeId, Role.Service, Confidence.High, RoleRule.DiImplementation,
                $"registered in DI as {binding.Lifetime} implementation of {binding.Service.Display} ({binding.Location.Path}:{binding.Location.StartLine})");
        }

        // Class name convention (Low).
        foreach (var t in code.Types.Where(t => t.Kind == Core.Code.TypeKind.Class && !roles.ContainsKey(t.Id)))
        {
            if (ConventionRole(t.Name) is { } role)
                roles[t.Id] = new TypeRole(t.Id, role, Confidence.Low, RoleRule.NameConvention, $"name ends with '{role}' (convention)");
        }

        // Interfaces.
        // interface → types that implement it directly, or interfaces that inherit it
        var implementers = relationships.TypeRelationships
            .Where(r => r.Kind == TypeRelationshipKind.Implements || types.GetValueOrDefault(r.FromTypeId)?.Kind == Core.Code.TypeKind.Interface)
            .ToLookup(r => r.ToTypeId, r => r.FromTypeId, StringComparer.Ordinal);
        foreach (var iface in code.Types.Where(t => t.Kind == Core.Code.TypeKind.Interface).OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            var bound = relationships.DiBindings
                .Where(b => b.Service.TypeId == iface.Id && b.Implementation?.TypeId is { } impl && roles.ContainsKey(impl))
                .Select(b => (Binding: b, Role: roles[b.Implementation!.TypeId!]))
                .ToList();
            if (bound.Select(b => b.Role.Role).Distinct().Count() == 1)
            {
                var weakest = bound.Max(b => b.Role.Confidence);
                roles[iface.Id] = new TypeRole(iface.Id, bound[0].Role.Role, weakest, RoleRule.DiServiceInterface,
                    $"DI service type bound to {string.Join(", ", bound.Select(b => b.Binding.Implementation!.Display).Distinct())}");
                continue;
            }

            var classes = AllImplementingClasses(iface.Id, implementers, types).Where(roles.ContainsKey).Select(id => roles[id]).ToList();
            var allClasses = AllImplementingClasses(iface.Id, implementers, types).ToList();
            if (classes.Count > 0 && classes.Count == allClasses.Count && classes.Select(r => r.Role).Distinct().Count() == 1)
            {
                roles[iface.Id] = new TypeRole(iface.Id, classes[0].Role, classes.Max(r => r.Confidence), RoleRule.ImplementedBy,
                    $"implemented only by {classes[0].Role.ToString().ToLowerInvariant()} classes: {string.Join(", ", classes.Select(r => r.TypeId).Order(StringComparer.Ordinal))}");
                continue;
            }

            if (ConventionRole(iface.Name) is { } role)
                roles[iface.Id] = new TypeRole(iface.Id, role, Confidence.Low, RoleRule.NameConvention, $"name ends with '{role}' (convention)");
        }

        return roles.Values.OrderBy(r => r.TypeId, StringComparer.Ordinal).ToList();
    }

    /// <summary>Classes implementing the interface directly or through interface inheritance.</summary>
    private static IEnumerable<string> AllImplementingClasses(string interfaceId, ILookup<string, string> implementers, Dictionary<string, TypeNode> types)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>([interfaceId]);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var implementer in implementers[current])
            {
                if (!seen.Add(implementer))
                    continue;
                if (types.GetValueOrDefault(implementer)?.Kind == Core.Code.TypeKind.Interface)
                    queue.Enqueue(implementer);
            }
        }
        return seen.Where(id => types.GetValueOrDefault(id)?.Kind is Core.Code.TypeKind.Class or Core.Code.TypeKind.Record);
    }

    private static Role? ConventionRole(string name)
        => name.EndsWith("Repository", StringComparison.Ordinal) ? Role.Repository
            : name.EndsWith("Service", StringComparison.Ordinal) ? Role.Service
            : null;

    /// <summary>
    /// EF Core members that reach the database. Configuration (UseSqlServer, AddDbContext, options and model builders) lives in
    /// the same assemblies but accesses no data, so a startup class calling it is not a repository.
    /// </summary>
    private static readonly string[] EfDataAccessPrefixes =
    [
        "M:Microsoft.EntityFrameworkCore.DbContext.", "P:Microsoft.EntityFrameworkCore.DbContext.",
        "M:Microsoft.EntityFrameworkCore.DbSet`1.", "P:Microsoft.EntityFrameworkCore.DbSet`1.",
        "M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.",
        "M:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.",
        "M:Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade.",
        "M:Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.",
    ];

    private static bool IsDataAccess(CallEdge call)
        => call.TargetAssembly == "Dapper"
           || call.TargetAssembly.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
              && EfDataAccessPrefixes.Any(p => call.TargetDocumentationId.StartsWith(p, StringComparison.Ordinal))
           || CommandExecutionPrefixes.Any(p => call.TargetDocumentationId.StartsWith(p, StringComparison.Ordinal));

    // ================================================================== symbol helpers

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
            operation = conversion.Operand;
        return operation;
    }

    private static string? ConstantString(IOperation? operation)
        => operation is not null && Unwrap(operation).ConstantValue is { HasValue: true, Value: string value } ? value : null;

    private static List<string>? ConstantStrings(IOperation? operation)
    {
        if (operation is null)
            return null;
        IEnumerable<IOperation>? elements = Unwrap(operation) switch
        {
            IArrayCreationOperation { Initializer: { } init } => init.ElementValues,
            ICollectionExpressionOperation collection => collection.Elements,
            _ => null,
        };
        if (elements is null)
            return null;
        var values = elements.Select(ConstantString).ToList();
        return values.Any(v => v is null) ? null : values.Cast<string>().ToList();
    }

    private static bool IsAttribute(AttributeData attribute, string ns, string name)
        => attribute.AttributeClass is { } c && TypeIds.IsType(c, ns, name);

    private static bool DerivesFrom(INamedTypeSymbol type, string ns, string name)
    {
        for (var t = (INamedTypeSymbol?)type; t is not null; t = t.BaseType)
        {
            if (TypeIds.IsType(t, ns, name))
                return true;
        }
        return false;
    }

    /// <summary>Attributes on the type and its base classes, most-derived first (route/area/controller attributes are inherited).</summary>
    private static IEnumerable<AttributeData> InheritedAttributes(INamedTypeSymbol type)
    {
        for (var t = (INamedTypeSymbol?)type; t is not null; t = t.BaseType)
        foreach (var a in t.GetAttributes())
            yield return a;
    }

    private static IEnumerable<IMethodSymbol> OverrideChain(IMethodSymbol method)
    {
        for (var m = method; m is not null; m = m.OverriddenMethod)
            yield return m;
    }

    private static bool IsObjectOverride(IMethodSymbol method)
        => method.IsOverride && OverrideChain(method).Last().ContainingType.SpecialType == SpecialType.System_Object;

    private static bool IsDisposeImplementation(IMethodSymbol method)
        => method.Name == "Dispose" && method.Parameters.Length == 0
           && method.ContainingType.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_IDisposable);

    private static bool IsPubliclyVisible(INamedTypeSymbol type)
        => type.DeclaredAccessibility == Accessibility.Public && ContainingTypes(type).All(t => t.DeclaredAccessibility == Accessibility.Public);

    private static IEnumerable<INamedTypeSymbol> ContainingTypes(INamedTypeSymbol type)
    {
        for (var t = type.ContainingType; t is not null; t = t.ContainingType)
            yield return t;
    }

    // ================================================================== state

    private sealed class State(string solutionDirectory, CodeAnalysisResult analysis)
    {
        public string SolutionDirectory { get; } = solutionDirectory;
        public CodeAnalysisResult Analysis { get; } = analysis;
        public Dictionary<string, string> AssemblyToProject { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ControllerNode> Controllers { get; } = new(StringComparer.Ordinal);
        public Dictionary<(string Name, string Pattern, string? Area), ConventionalRoute> ConventionalRoutes { get; } = [];

        private readonly HashSet<string> _memberIds = analysis.Code.Members.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        private readonly Dictionary<(string FromId, string EndpointId, EndpointSource Source, string? Route), (ExposesEdge Edge, HashSet<string> Tfms, List<string> TfmOrder)> _exposes = [];
        private readonly Dictionary<string, List<string>> _tfmOrder = new(StringComparer.Ordinal);
        private readonly List<AnalysisDiagnostic> _diagnostics = [];
        private readonly HashSet<AnalysisDiagnostic> _seen = [];

        public void AddEndpoint(
            string verb, string route, string fromId, EndpointSource source, HandlerKind handlerKind, string? controllerTypeId,
            string? conventionalRouteName, SourceLocation location, string tfm, string projectId)
        {
            var endpointId = $"{verb} {route}";
            var key = (fromId, endpointId, source, conventionalRouteName);
            if (!_exposes.TryGetValue(key, out var entry))
            {
                var order = Analysis.Code.Types.FirstOrDefault(t => t.ProjectId == projectId)?.TargetFrameworks.ToList() ?? [tfm];
                entry = (new ExposesEdge(fromId, endpointId, source, handlerKind, controllerTypeId, conventionalRouteName, location, []),
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase), order);
                _exposes[key] = entry;
            }
            entry.Tfms.Add(tfm);
        }

        public void Diagnostic(string code, string message, string projectId, SourceLocation location)
        {
            var d = new AnalysisDiagnostic(DiagnosticSeverity.Warning, code, DiagnosticSource.CodeAnalysis, message, projectId, location);
            if (_seen.Add(d))
                _diagnostics.Add(d);
        }

        public SourceLocation Location(SyntaxNode node)
        {
            var span = node.GetLocation().GetLineSpan();
            return new SourceLocation(
                PathUtil.ToId(SolutionDirectory, Path.GetFullPath(node.SyntaxTree.FilePath)),
                span.StartLinePosition.Line + 1,
                span.EndLinePosition.Line + 1);
        }

        /// <summary>Inventory member ID of a method/property in the solution, or null.</summary>
        public string? MemberId(ISymbol symbol)
        {
            var definition = symbol.OriginalDefinition;
            if (definition.ContainingAssembly is null || !AssemblyToProject.TryGetValue(definition.ContainingAssembly.Identity.Name, out var projectId))
                return null;
            var suffix = definition.ContainingType is { } t ? TypeIds.FileLocalSuffix(t, SolutionDirectory) : null;
            var id = $"{projectId}|{definition.GetDocumentationCommentId()}" + (suffix is null ? "" : "@" + suffix);
            return _memberIds.Contains(id) ? id : null;
        }

        /// <summary>The inventory member containing a position (lambdas and local functions resolve to their containing member).</summary>
        public string EnclosingMemberId(SemanticModel model, int position, string projectId)
        {
            var symbol = model.GetEnclosingSymbol(position);
            while (symbol is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction })
                symbol = symbol.ContainingSymbol;
            if (symbol is IMethodSymbol { AssociatedSymbol: IPropertySymbol property })
                symbol = property;
            return (symbol is null ? null : MemberId(symbol)) ?? projectId;
        }

        public ApiSurface ToSurface(List<TypeRole> roles)
        {
            var exposes = _exposes.Values
                .Select(e => e.Edge with { TargetFrameworks = e.TfmOrder.Where(e.Tfms.Contains).ToList() })
                .OrderBy(e => e.EndpointId, StringComparer.Ordinal)
                .ThenBy(e => e.FromId, StringComparer.Ordinal)
                .ToList();

            foreach (var group in exposes.GroupBy(e => e.EndpointId).Where(g => g.Select(e => e.FromId).Distinct().Count() > 1))
            {
                var first = group.First();
                Diagnostic(DiagnosticCodes.DuplicateEndpoint,
                    $"Endpoint '{group.Key}' is exposed by more than one handler: {string.Join(", ", group.Select(e => e.FromId).Distinct())} (ambiguous at runtime unless constraints/order disambiguate).",
                    first.ControllerTypeId?.Split('|')[0] ?? first.FromId.Split('|')[0], first.Location);
            }

            var endpoints = exposes
                .Select(e => e.EndpointId).Distinct()
                .Select(id => new EndpointNode(id, id[..id.IndexOf(' ')], id[(id.IndexOf(' ') + 1)..]))
                .OrderBy(e => e.Id, StringComparer.Ordinal)
                .ToList();

            return new ApiSurface(
                Controllers.Values.OrderBy(c => c.TypeId, StringComparer.Ordinal).ToList(),
                endpoints,
                exposes,
                ConventionalRoutes.Values.OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Pattern, StringComparer.Ordinal).ToList(),
                roles,
                _diagnostics
                    .OrderBy(d => d.ProjectId ?? "", StringComparer.Ordinal)
                    .ThenBy(d => d.Location?.Path ?? "", StringComparer.Ordinal)
                    .ThenBy(d => d.Location?.StartLine ?? 0)
                    .ThenBy(d => d.Code, StringComparer.Ordinal)
                    .ThenBy(d => d.Message, StringComparer.Ordinal)
                    .ToList());
        }
    }
}
