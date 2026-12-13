using AppGraph.Core.Frontend;

namespace AppGraph.Tests.Frontend;

/// <summary>Stage 7c: injections, calls, routes, navigations and bootstrap of fixtures/SampleShop/ui and fixtures/FrontendEdgeCases.</summary>
[Collection(FrontendCollection.Name)]
public class FrontendRelationshipTests(FrontendFixture fixture)
{
    private void SkipIfUnavailable() => Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

    /// <summary>`file#Name.member` → `Name.member`; a file path (module-level code) stays as it is.</summary>
    private static string Short(string? id) => id is null ? "-" : id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;

    private static string Ref(SymbolReference? r) => r is null ? "-"
        : (r.Resolution is ReferenceResolution.Solution or ReferenceResolution.Local ? Short(r.SymbolId) : $"{r.Name}@{r.Module}")
          + (r.Via is null ? "" : $" ({r.Via})")
          + (r.Resolution is ReferenceResolution.Solution or ReferenceResolution.External ? "" : $" [{r.Resolution}]");

    private static string Route(ClientRoute r)
        => $"{r.Id} path={r.Path ?? "-"} parent={r.Parent ?? "-"} component={Ref(r.Component)} loadComponent={Ref(r.LoadComponent)} loadChildren={Ref(r.LoadChildren)} " +
           $"redirect={r.RedirectTo ?? "-"}>{r.RedirectFullPath ?? "-"} pathMatch={r.PathMatch} guards=[{string.Join(", ", r.Guards.Select(g => $"{g.Kind} {Ref(g.Ref)}"))}] " +
           $"title={r.Title ?? "-"} at {r.DefinedIn.Path}:{r.DefinedIn.StartLine}";

    [SkippableFact]
    public void Bootstrap_and_injections()
    {
        SkipIfUnavailable();
        var ui = fixture.SampleShopUi;
        var bootstrap = Assert.Single(ui.Bootstrap);
        Assert.Equal(("src/main.ts", 5, BootstrapKind.Standalone, "App", "appConfig"), (bootstrap.File, bootstrap.Line, bootstrap.Kind, Ref(bootstrap.Root), Ref(bootstrap.Config)));

        Assert.Equal(
            [
                "AdminDashboard AdminDashboard.router InjectFunction - Router@@angular/router line 15",
                // inject() inside a functional guard: the function is the receiver.
                "adminGuard - InjectFunction - AuthService line 7",
                "adminGuard - InjectFunction - Router@@angular/router line 8",
                "PlaceOrder PlaceOrder.orders InjectFunction - OrderService line 15",
                "PlaceOrder PlaceOrder.router InjectFunction - Router@@angular/router line 16",
                "ProductDetail ProductDetail.constructor Constructor productService ProductService line 18",
                "ProductList ProductList.products InjectFunction - ProductService line 16",
                "ProductList ProductList.router InjectFunction - Router@@angular/router line 17",
                // HttpClient is imported from @angular/common/http; its npm package is @angular/common.
                "OrderService OrderService.constructor Constructor http HttpClient@@angular/common line 10",
                "ProductService ProductService.http InjectFunction - HttpClient@@angular/common line 10",
                "HighlightDirective HighlightDirective.element InjectFunction - ElementRef@@angular/core line 5",
                // @Inject(LOCALE_ID): the token, not the parameter's type (string).
                "PricePipe PricePipe.constructor Constructor locale LOCALE_ID@@angular/core line 6",
            ],
            ui.Injections.Select(i => $"{Short(i.Symbol)} {Short(i.Member)} {i.Kind} {i.Parameter ?? "-"} {Ref(i.Token)}{(i.Optional ? " optional" : "")} line {i.Line}"));
    }

    [SkippableFact]
    public void Calls_resolve_through_injected_services_to_their_methods()
    {
        SkipIfUnavailable();
        var calls = fixture.SampleShopUi.Calls;
        string Text(FrontendCall c) => $"{Short(c.From)} {c.Kind} {(c.Target.SymbolId is null ? $"{c.Target.Name}@{c.Target.Module}" : Short(c.Target.SymbolId))} {string.Join(",", c.Lines)}";

        Assert.Equal(
            [
                "adminGuard Call AuthService.isAdmin 8",
                "PlaceOrder.submit Call OrderService.placeOrder 20",
                "ProductDetail.ngOnInit Call ProductService.getProduct 21",
                "ProductList.ngOnInit Call ProductService.getProducts 21",
            ],
            calls.Where(c => c.Target.Resolution == ReferenceResolution.Solution).Select(Text));

        // The HTTP calls Stage 7e will link to backend endpoints, and module-level code (main.ts) as a caller.
        Assert.Equal(
            [
                "OrderService.getOrder Call HttpClient.request@@angular/common 18",
                "OrderService.placeOrder Call HttpClient.post@@angular/common 13",
                "ProductService.getCategories Call HttpClient.get@@angular/common 28",
                "ProductService.getProduct Call HttpClient.get@@angular/common 18",
                "ProductService.getProducts Call HttpClient.get@@angular/common 14",
                "ProductService.getQuote Call HttpClient.get@@angular/common 23",
            ],
            calls.Where(c => c.Target.Name.StartsWith("HttpClient.", StringComparison.Ordinal)).Select(Text));
        Assert.Contains(calls, c => Text(c) == "src/main.ts Call bootstrapApplication@@angular/platform-browser 5");
        Assert.Contains(calls, c => Text(c) == "PlaceOrder.placed New EventEmitter@@angular/core 13");

        // With node_modules installed, every call site resolves.
        Assert.DoesNotContain(calls, c => c.Target.Resolution == ReferenceResolution.Unresolved);
        // Calls through function-typed values are named by their callee (this.max(), this.value(), next(req)), so
        // QuantityPicker.change's two signal reads are two caller -> target pairs.
        Assert.Equal(62, calls.Count);
        Assert.Contains(calls, c => Text(c) == "QuantityPicker.change Call this.max@@angular/core 18,20");
    }

    [SkippableFact]
    public void Routes_with_full_paths_lazy_targets_guards_and_redirects()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "route:/ path= parent=- component=- loadComponent=- loadChildren=- redirect=products>/products pathMatch=full guards=[] title=- at src/app/app.routes.ts:8",
                "route:/products path=products parent=- component=ProductList loadComponent=- loadChildren=- redirect=->- pathMatch=prefix guards=[] title=Products at src/app/app.routes.ts:9",
                "route:/products/:id path=products/:id parent=- component=ProductDetail loadComponent=- loadChildren=- redirect=->- pathMatch=prefix guards=[] title=- at src/app/app.routes.ts:10",
                "route:/orders/new/:productId path=orders/new/:productId parent=- component=- loadComponent=PlaceOrder (lazy) loadChildren=- redirect=->- pathMatch=prefix guards=[] title=- at src/app/app.routes.ts:12",
                "route:/admin path=admin parent=- component=- loadComponent=- loadChildren=ADMIN_ROUTES (lazy) redirect=->- pathMatch=prefix guards=[canActivate adminGuard] title=- at src/app/app.routes.ts:14",
                // Loaded by loadChildren: children of /admin, defined in another file. The empty-path child shares /admin.
                "route:/admin#2 path= parent=route:/admin component=AdminDashboard loadComponent=- loadChildren=- redirect=->- pathMatch=prefix guards=[] title=- at src/app/admin/admin.routes.ts:7",
                "route:/admin/orders path=orders parent=route:/admin#2 component=AdminOrders loadComponent=- loadChildren=- redirect=->- pathMatch=prefix guards=[] title=- at src/app/admin/admin.routes.ts:11",
                // A relative redirect, resolved against its parent.
                "route:/admin/stock path=stock parent=route:/admin#2 component=- loadComponent=- loadChildren=- redirect=orders>/admin/orders pathMatch=prefix guards=[] title=- at src/app/admin/admin.routes.ts:13",
                "route:/** path=** parent=- component=NotFound loadComponent=- loadChildren=- redirect=->- pathMatch=prefix guards=[] title=- at src/app/app.routes.ts:15",
            ],
            fixture.SampleShopUi.Routes.Select(Route));
        Assert.All(fixture.SampleShopUi.Routes, r => Assert.True(r.Mounted));
    }

    [SkippableFact]
    public void Navigations_are_matched_to_routes_like_the_angular_router()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "AdminDashboard.openOrders navigateByUrl /admin/orders -> route:/admin/orders Matched line 18",
                "PlaceOrder.submit navigate /products -> route:/products Matched line 24",
                // A dynamic segment matches the :id parameter.
                "ProductList.open navigate /products/{productId} -> route:/products/:id Matched line 25",
            ],
            fixture.SampleShopUi.Navigations.Where(n => n.Method != "routerLink").Select(n => $"{Short(n.From)} {n.Method} {n.Pattern} -> {n.RouteId} {n.Resolution} line {n.Line}"));
    }

    [SkippableFact]
    public void Edge_cases_routes_navigations_and_injections_without_node_modules()
    {
        SkipIfUnavailable();
        var edge = fixture.EdgeCases;
        Assert.Equal(
            [
                "route:/known path=known parent=- component=edge-components.ts#ConfigDriven",
                "route:/missing path=missing parent=- component=-",
                "route:/no-export path=no-export parent=- component=-",
                "route:/computed path=computed parent=- component=-",
                // Not mounted: no full path, an ID from where it is defined.
                "route?:projects/admin/src/app/ng/routing.ts:22 path=lost parent=- component=edge-components.ts#ConfigDriven",
            ],
            edge.Routes.Select(r => $"{r.Id} path={r.Path} parent={r.Parent ?? "-"} component={(r.Component?.SymbolId is { } id ? id[(id.LastIndexOf('/') + 1)..] : "-")}"));
        Assert.Equal(["Nope@./does-not-exist (lazy) [Unresolved]"], edge.Routes.Where(r => r.LoadComponent is not null).Select(r => Ref(r.LoadComponent)));
        Assert.Equal(["NOT_THERE@./edge-components (lazy) [Unresolved]"], edge.Routes.Where(r => r.LoadChildren is not null).Select(r => Ref(r.LoadChildren)));
        Assert.False(edge.Routes[^1].Mounted);

        Assert.Equal(
            [
                "navigateByUrl - -> - Dynamic",
                "navigate /nowhere -> - Unmatched",
                "navigate /known -> route:/known Matched",
                "navigate /details -> - Relative",
            ],
            edge.Navigations.Select(n => $"{n.Method} {n.Pattern ?? "-"} -> {n.RouteId ?? "-"} {n.Resolution}"));

        // Router comes from the import declaration (no type information); `options` has no token (FE137).
        Assert.Equal(["http HttpClient@@angular/common/http [Unresolved]", "router Router@@angular/router [Unresolved]"],
            edge.Injections.Select(i => $"{i.Parameter} {Ref(i.Token)}"));

        // `new` on a class without an explicit constructor resolves to the class.
        Assert.Contains(edge.Calls, c => c.Kind == FrontendCallKind.New && c.Target.SymbolId == "projects/admin/src/app/admin-shell.ts#AdminShell");
    }
}
