using AppGraph.Core.Code;

namespace AppGraph.Core.Frontend;

/// <summary>A TypeScript file of the workspace and the projects that compile it (a library can be compiled by several).</summary>
public sealed record FrontendFile(string Path, IReadOnlyList<string> Projects);

public enum FrontendSymbolKind
{
    Class,
    Interface,
    Enum,
    TypeAlias,
    Function,

    /// <summary>Exported top-level variable, e.g. <c>routes</c>, <c>appConfig</c>, <c>environment</c>.</summary>
    Variable,
}

/// <summary>
/// Stage 7b: a top-level declaration of a workspace source file. Classes, interfaces, enums, type aliases and functions
/// are listed whether exported or not; variables only when exported.
/// </summary>
/// <param name="Id">Stable ID: <c>&lt;file&gt;#&lt;name&gt;</c>, e.g. <c>src/app/products/product-list.ts#ProductList</c>.</param>
/// <param name="IsDefault">Declared with <c>export default</c> (an anonymous default export is named <c>default</c>).</param>
/// <param name="Angular">Angular metadata when the class has an Angular decorator; null otherwise.</param>
/// <param name="Extends">Base class (classes) or base interfaces (interfaces).</param>
/// <param name="Members">Class members in declaration order; interface/enum members with name, kind, type and line only.</param>
public sealed record FrontendSymbol(
    string Id,
    string Name,
    FrontendSymbolKind Kind,
    string File,
    bool Exported,
    bool IsDefault,
    SourceLocation Location,
    AngularMetadata? Angular,
    IReadOnlyList<SymbolReference> Extends,
    IReadOnlyList<SymbolReference> Implements,
    IReadOnlyList<FrontendMember> Members);

public enum ReferenceResolution
{
    /// <summary>A symbol of the workspace (<see cref="SymbolReference.SymbolId"/> is set for top-level ones).</summary>
    Solution,

    /// <summary>A declaration in an npm package (<see cref="SymbolReference.Module"/> is the package name, e.g. <c>@angular/common</c>
    /// for HttpClient imported from @angular/common/http), or "typescript" for built-in types.</summary>
    External,

    /// <summary>Not resolvable by the type checker; <see cref="SymbolReference.Module"/> is the import's module specifier when known.</summary>
    Unresolved,

    /// <summary>Declared inside another symbol (a local function, an object-literal method); <see cref="SymbolReference.SymbolId"/>
    /// is the containing symbol or member.</summary>
    Local,
}

/// <summary>A reference from Angular metadata or a heritage clause, e.g. <c>RouterLink</c> from <c>@angular/router</c>.</summary>
/// <param name="Via">How it is referenced, when not directly: <c>forRoot()</c>, <c>call</c>, <c>forwardRef</c>,
/// <c>useClass X</c>, <c>useExisting X</c>, <c>useFactory</c>, <c>useValue</c>.</param>
public sealed record SymbolReference(string Name, string? SymbolId, string? Module, ReferenceResolution Resolution, string? Via);

public enum AngularKind
{
    Component,
    Directive,
    Pipe,
    Injectable,
    NgModule,
}

public enum DetectionConfidence
{
    /// <summary>The type checker resolved the decorator to its declaration in @angular/core.</summary>
    High,

    /// <summary>@angular/core is not installed: recognized from the import declaration only.</summary>
    Medium,
}

public enum StandaloneSource
{
    /// <summary>Set in the decorator.</summary>
    Explicit,

    /// <summary>Not set: Angular's default for the workspace's version (true since Angular 19).</summary>
    Default,
}

/// <summary>Angular decorator metadata. Lists are empty when the decorator kind has no such property.</summary>
/// <param name="Standalone">Null when it cannot be known (not a literal, or the Angular version is unknown).</param>
/// <param name="StyleUrls">Workspace-relative paths of <c>styleUrl</c>/<c>styleUrls</c>.</param>
/// <param name="Pure">Pipes: <c>pure</c> (Angular's default is true).</param>
/// <param name="ProvidedIn">Injectables: <c>root</c>, <c>platform</c>, <c>any</c>, or the name of a module.</param>
public sealed record AngularMetadata(
    AngularKind Kind,
    DetectionConfidence Confidence,
    string? Selector,
    string? ExportAs,
    bool? Standalone,
    StandaloneSource? StandaloneSource,
    AngularTemplate? Template,
    IReadOnlyList<string> StyleUrls,
    IReadOnlyList<SymbolReference> Imports,
    IReadOnlyList<SymbolReference> Providers,
    IReadOnlyList<SymbolReference> Declarations,
    IReadOnlyList<SymbolReference> Exports,
    IReadOnlyList<SymbolReference> Bootstrap,
    string? PipeName,
    bool? Pure,
    string? ProvidedIn);

/// <summary>A component template: a separate file (<c>templateUrl</c>), or inline in the component file with its lines.</summary>
public sealed record AngularTemplate(bool Inline, string Path, int? StartLine, int? EndLine);

public enum FrontendMemberKind
{
    Constructor,
    Method,
    Property,
    Getter,
    Setter,
    EnumMember,
}

/// <param name="Id"><c>&lt;symbol id&gt;.&lt;name&gt;</c>; a setter next to a same-named getter gets <c>:set</c>.</param>
/// <param name="Access">public / protected / private (also for #private); null for interface and enum members.</param>
/// <param name="Type">The declared type annotation as written, or null when inferred.</param>
/// <param name="Decorators">Angular member decorators: Input, Output, HostListener, HostBinding, ViewChild, ...</param>
/// <param name="Signal">Angular signal API initializing the property: input, input.required, model, output, viewChild, ...</param>
/// <param name="LifecycleHook">An Angular lifecycle hook (ngOnInit, ...) on an Angular class.</param>
/// <param name="Line">First line of the declaration, decorators included.</param>
public sealed record FrontendMember(
    string Id,
    string Name,
    FrontendMemberKind Kind,
    string? Access,
    bool Static,
    bool Async,
    bool Readonly,
    string? Type,
    IReadOnlyList<string> Decorators,
    string? Signal,
    bool LifecycleHook,
    IReadOnlyList<FrontendParameter> Parameters,
    int Line);

/// <param name="Property">For constructor parameter properties: their modifiers, e.g. <c>private readonly</c>.</param>
public sealed record FrontendParameter(string Name, string? Type, bool Optional, string? Property);
