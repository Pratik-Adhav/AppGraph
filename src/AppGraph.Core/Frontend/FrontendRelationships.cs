using AppGraph.Core.Code;

namespace AppGraph.Core.Frontend;

public enum InjectionKind
{
    /// <summary>A constructor parameter of an Angular class (token: @Inject argument, or the declared type).</summary>
    Constructor,

    /// <summary>A call to Angular's <c>inject()</c> (in a field initializer, constructor, or a function such as a guard).</summary>
    InjectFunction,
}

/// <summary>Stage 7c: something Angular's dependency injection provides to a class or function.</summary>
/// <param name="Symbol">The class or function that receives it.</param>
/// <param name="Member">The member that asks for it (constructor, field), or null when it is the function itself.</param>
/// <param name="Parameter">Constructor parameter name, for <see cref="InjectionKind.Constructor"/>.</param>
/// <param name="Token">What is injected: a workspace class/token, or e.g. <c>HttpClient</c> from <c>@angular/common</c>.</param>
/// <param name="Flags">Resolution modifiers: Self, SkipSelf, Host.</param>
public sealed record FrontendInjection(
    string Symbol,
    string? Member,
    InjectionKind Kind,
    string? Parameter,
    SymbolReference Token,
    bool Optional,
    IReadOnlyList<string> Flags,
    int Line);

public enum FrontendCallKind
{
    Call,
    New,
}

/// <summary>
/// Stage 7c: calls from one caller to one target, resolved by the TypeScript type checker, with every line it happens on.
/// </summary>
/// <param name="From">Caller: a member ID, a function/variable ID, or a file path for module-level code (e.g. main.ts).</param>
/// <param name="Target">Solution (member/function ID), Local (declared inside <see cref="SymbolReference.SymbolId"/>),
/// External (npm package or "typescript" for built-ins), or Unresolved (untyped; the callee text is the name).</param>
public sealed record FrontendCall(string From, FrontendCallKind Kind, SymbolReference Target, IReadOnlyList<int> Lines);

/// <summary>Stage 7c: one route of the Angular router configuration.</summary>
/// <param name="Id"><c>route:&lt;full path&gt;</c> (with <c>(outlet)</c> for named outlets, <c>#2</c> for a second route with the
/// same full path, e.g. an empty-path child); <c>route?:&lt;file&gt;:&lt;line&gt;</c> for routes nothing mounts.</param>
/// <param name="FullPath">The URL path it is reached at, e.g. <c>/products/:id</c>; null when not mounted.</param>
/// <param name="Parent">The parent route's ID (children, or routes loaded by loadChildren).</param>
/// <param name="Mounted">Reached from provideRouter / RouterModule.forRoot (directly, or through children / loadChildren).</param>
/// <param name="LoadChildren">The routes array or NgModule loaded lazily; its routes are this route's children.</param>
/// <param name="RedirectFullPath">The redirect target as a full path (relative redirects resolved against the parent).</param>
/// <param name="PathMatch">"prefix" (Angular's default) or "full".</param>
public sealed record ClientRoute(
    string Id,
    string? Path,
    string? FullPath,
    string? Parent,
    bool Mounted,
    SourceLocation DefinedIn,
    SymbolReference? Component,
    SymbolReference? LoadComponent,
    SymbolReference? LoadChildren,
    string? RedirectTo,
    string? RedirectFullPath,
    string PathMatch,
    string? Outlet,
    string? Title,
    IReadOnlyList<RouteGuard> Guards,
    IReadOnlyList<RouteResolver> Resolvers);

/// <param name="Kind">canActivate, canActivateChild, canDeactivate, canMatch or canLoad.</param>
public sealed record RouteGuard(string Kind, SymbolReference Ref);

public sealed record RouteResolver(string Key, SymbolReference Ref);

public enum NavigationResolution
{
    /// <summary>Matched a route (the first one in configuration order, as the Angular router does).</summary>
    Matched,

    /// <summary>Only the <c>**</c> route matches.</summary>
    Wildcard,

    /// <summary>No route matches.</summary>
    Unmatched,

    /// <summary>The URL is not statically known.</summary>
    Dynamic,

    /// <summary>Relative to the current route (<c>relativeTo</c>); depends on where the user is.</summary>
    Relative,
}

/// <summary>A navigation: <c>router.navigate(...)</c> / <c>router.navigateByUrl(...)</c> (7c) or a template <c>routerLink</c> (7d).</summary>
/// <param name="From">The calling member (code), or the component whose template has the routerLink.</param>
/// <param name="Method">navigate, navigateByUrl or routerLink.</param>
/// <param name="Pattern">The target as a path, dynamic parts in braces: <c>/products/{productId}</c>. Relative routerLinks are
/// resolved against the route that renders the component; unresolved relative ones keep their relative text.</param>
/// <param name="Line">File line: in the code, or in the template file for routerLink.</param>
public sealed record FrontendNavigation(string From, string Method, string? Pattern, string? RouteId, NavigationResolution Resolution, int Line);

public enum BootstrapKind
{
    /// <summary><c>bootstrapApplication(App, appConfig)</c>.</summary>
    Standalone,

    /// <summary><c>platformBrowserDynamic().bootstrapModule(AppModule)</c>.</summary>
    NgModule,
}

/// <summary>Stage 7c: how the application starts.</summary>
public sealed record FrontendBootstrap(string File, int Line, BootstrapKind Kind, SymbolReference Root, SymbolReference? Config);
