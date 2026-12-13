using AppGraph.Core.Frontend;

namespace AppGraph.Tests.Frontend;

/// <summary>Stage 7b: symbols and Angular metadata of fixtures/SampleShop/ui and fixtures/FrontendEdgeCases.</summary>
[Collection(FrontendCollection.Name)]
public class FrontendSymbolTests(FrontendFixture fixture)
{
    private void SkipIfUnavailable() => Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

    private static string Refs(IEnumerable<SymbolReference> refs)
        => string.Join(", ", refs.Select(r => (r.Resolution == ReferenceResolution.Solution ? r.SymbolId : $"{r.Name}@{r.Module}") + (r.Via is null ? "" : $" ({r.Via})")));

    /// <summary>One line with every Angular metadata value, so a whole class is checked exactly.</summary>
    private static string Angular(FrontendSymbol s)
    {
        var a = s.Angular!;
        var template = a.Template is null ? "-" : a.Template.Inline ? $"inline {a.Template.StartLine}-{a.Template.EndLine}" : a.Template.Path;
        var standalone = a.Standalone is null ? "?" : a.Standalone.Value ? "true" : "false";
        var pure = a.Pure is null ? "-" : a.Pure.Value ? "true" : "false";
        return $"{s.Name} {a.Kind}/{a.Confidence} selector={a.Selector ?? "-"} standalone={standalone}({a.StandaloneSource?.ToString() ?? "-"}) template={template} " +
               $"styles=[{string.Join(", ", a.StyleUrls)}] imports=[{Refs(a.Imports)}] providers=[{Refs(a.Providers)}] declarations=[{Refs(a.Declarations)}] " +
               $"exports=[{Refs(a.Exports)}] pipe={a.PipeName ?? "-"}/{pure} providedIn={a.ProvidedIn ?? "-"} exportAs={a.ExportAs ?? "-"}";
    }

    private static string Member(FrontendMember m)
    {
        var flags = string.Join(" ", new[] { m.Static ? "static" : null, m.Async ? "async" : null, m.Readonly ? "readonly" : null, m.LifecycleHook ? "hook" : null }.OfType<string>());
        var parameters = string.Join(", ", m.Parameters.Select(p => $"{(p.Property is null ? "" : p.Property + " ")}{p.Name}{(p.Optional ? "?" : "")}: {p.Type ?? "?"}"));
        return $"{m.Id[(m.Id.IndexOf('#') + 1)..]} {m.Kind} {m.Access}{(flags.Length > 0 ? " " + flags : "")} type={m.Type ?? "-"}" +
               $"{(m.Decorators.Count > 0 ? " @" + string.Join(" @", m.Decorators) : "")}{(m.Signal is null ? "" : " signal=" + m.Signal)}" +
               $"{(m.Parameters.Count > 0 ? $" ({parameters})" : "")} line {m.Line}";
    }

    private FrontendSymbol Ui(string name) => fixture.SampleShopUi.Symbols.Single(s => s.Name == name && s.Kind == FrontendSymbolKind.Class);

    [SkippableFact]
    public void SampleShop_ui_files_and_symbol_ids()
    {
        SkipIfUnavailable();
        var ui = fixture.SampleShopUi;
        Assert.Equal(28, ui.Files.Count);
        Assert.All(ui.Files, f => Assert.Equal(["sampleshop-ui"], f.Projects));
        Assert.Equal(ui.Projects.Single().SourceFiles, ui.Files.Select(f => f.Path));

        Assert.Equal(
            [
                "src/app/admin/admin-dashboard.ts#AdminDashboard Class",
                "src/app/admin/admin-orders.ts#AdminOrders Class",
                "src/app/admin/admin.guard.ts#adminGuard Variable",
                "src/app/admin/admin.routes.ts#ADMIN_ROUTES Variable",
                "src/app/app.config.ts#appConfig Variable",
                "src/app/app.routes.ts#routes Variable",
                "src/app/app.ts#App Class",
                "src/app/legacy/legacy-banner.ts#LegacyBanner Class",
                "src/app/legacy/legacy.module.ts#LegacyModule Class",
                "src/app/models/product.ts#Product Interface",
                "src/app/models/product.ts#PlaceOrderRequest Interface",
                "src/app/models/product.ts#OrderStatus Enum",
                "src/app/models/product.ts#ProductId TypeAlias",
                "src/app/not-found.ts#NotFound Class",
                "src/app/orders/place-order.ts#PlaceOrder Class",
                "src/app/products/product-card.ts#ProductCard Class",
                "src/app/products/product-detail.ts#ProductDetail Class",
                "src/app/products/product-list.ts#ProductList Class",
                "src/app/services/auth.service.ts#AuthService Class",
                "src/app/services/health.ts#checkHealth Function",
                "src/app/services/order.service.ts#OrderService Class",
                "src/app/services/product.service.ts#ProductService Class",
                "src/app/shared/api-version.interceptor.ts#apiVersionInterceptor Variable",
                "src/app/shared/error.interceptor.ts#errorInterceptor Variable",
                "src/app/shared/highlight.directive.ts#HighlightDirective Class",
                "src/app/shared/price.pipe.ts#PricePipe Class",
                "src/app/shared/quantity-picker.ts#QuantityPicker Class",
                "src/app/shared/recently-viewed.ts#RecentlyViewed Class",
                "src/environments/environment.development.ts#environment Variable",
                "src/environments/environment.ts#environment Variable",
            ],
            ui.Symbols.Select(s => $"{s.Id} {s.Kind}"));
        Assert.All(ui.Symbols, s => Assert.True(s.Exported));
    }

    [SkippableFact]
    public void SampleShop_ui_angular_metadata()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "AdminDashboard Component/High selector=app-admin-dashboard standalone=true(Default) template=inline 7-12 styles=[] imports=[RouterOutlet@@angular/router, RouterLink@@angular/router] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "AdminOrders Component/High selector=app-admin-orders standalone=true(Default) template=inline 5-5 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "App Component/High selector=app-root standalone=true(Default) template=src/app/app.html styles=[] imports=[RouterOutlet@@angular/router, RouterLink@@angular/router] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "LegacyBanner Component/High selector=app-legacy-banner standalone=false(Explicit) template=inline 8-8 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "LegacyModule NgModule/High selector=- standalone=?(-) template=- styles=[] imports=[CommonModule@@angular/common] providers=[] declarations=[src/app/legacy/legacy-banner.ts#LegacyBanner] exports=[src/app/legacy/legacy-banner.ts#LegacyBanner] pipe=-/- providedIn=- exportAs=-",
                "NotFound Component/High selector=app-not-found standalone=true(Default) template=inline 5-5 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "PlaceOrder Component/High selector=app-place-order standalone=true(Default) template=src/app/orders/place-order.html styles=[] imports=[src/app/shared/quantity-picker.ts#QuantityPicker] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                // Imported as NgComponent: still Angular's Component.
                "ProductCard Component/High selector=app-product-card standalone=true(Default) template=inline 11-17 styles=[] imports=[CurrencyPipe@@angular/common, src/app/shared/highlight.directive.ts#HighlightDirective] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "ProductDetail Component/High selector=app-product-detail standalone=true(Explicit) template=src/app/products/product-detail.html styles=[] imports=[CurrencyPipe@@angular/common, RouterLink@@angular/router] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "ProductList Component/High selector=app-product-list standalone=true(Default) template=src/app/products/product-list.html styles=[src/app/products/product-list.css] imports=[src/app/products/product-card.ts#ProductCard, src/app/shared/price.pipe.ts#PricePipe] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "AuthService Injectable/High selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=root exportAs=-",
                "OrderService Injectable/High selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=root exportAs=-",
                "ProductService Injectable/High selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=root exportAs=-",
                "HighlightDirective Directive/High selector=[appHighlight] standalone=true(Default) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=appHighlight",
                "PricePipe Pipe/High selector=- standalone=true(Default) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=price/false providedIn=- exportAs=-",
                "QuantityPicker Component/High selector=app-quantity-picker standalone=true(Default) template=inline 6-10 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "RecentlyViewed Component/High selector=app-recently-viewed standalone=true(Default) template=inline 8-8 styles=[] imports=[RouterLink@@angular/router] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
            ],
            fixture.SampleShopUi.Symbols.Where(s => s.Angular is not null).Select(Angular));
    }

    [SkippableFact]
    public void Class_members_with_signals_decorators_hooks_and_injection_parameters()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "QuantityPicker.value Property public readonly type=- signal=model line 13",
                "QuantityPicker.max Property public readonly type=- signal=input.required line 14",
                "QuantityPicker.limitReached Property public readonly type=- signal=output line 15",
                "QuantityPicker.change Method public type=void (delta: number) line 17",
            ],
            Ui("QuantityPicker").Members.Select(Member));

        Assert.Equal(
            [
                "ProductDetail.id Property public type=- @Input line 15",
                "ProductDetail.product Property protected type=Product line 16",
                "ProductDetail.constructor Constructor public type=- (private readonly productService: ProductService) line 18",
                "ProductDetail.ngOnInit Method public hook type=void line 20",
            ],
            Ui("ProductDetail").Members.Select(Member));

        Assert.Equal(
            [
                "PlaceOrder.productId Property public type=number @Input line 12",
                "PlaceOrder.placed Property public type=- @Output line 13",
                "PlaceOrder.orders Property private readonly type=- line 15",
                "PlaceOrder.router Property private readonly type=- line 16",
                "PlaceOrder.quantity Property protected type=- line 17",
                "PlaceOrder.submit Method public type=void line 19",
            ],
            Ui("PlaceOrder").Members.Select(Member));

        // A member's line is where its declaration starts, decorators included (@HostListener on line 7, onEnter on line 8).
        Assert.Equal(["HighlightDirective.element Property private readonly type=- line 5",
                      "HighlightDirective.onEnter Method public type=void @HostListener line 7",
                      "HighlightDirective.onLeave Method public type=void @HostListener line 12"],
            Ui("HighlightDirective").Members.Select(Member));

        Assert.Equal(["OrderService.constructor Constructor public type=- (private readonly http: HttpClient) line 10",
                      "OrderService.placeOrder Method public type=Observable<unknown> (request: PlaceOrderRequest) line 12",
                      "OrderService.getOrder Method public type=Observable<unknown> (id: string) line 17"],
            Ui("OrderService").Members.Select(Member));

        // A lifecycle hook is only one on an Angular class; heritage resolves to the package it comes from.
        Assert.Equal(["OnInit@@angular/core"], Ui("ProductDetail").Implements.Select(r => $"{r.Name}@{r.Module}"));
        Assert.Equal(["PipeTransform@@angular/core"], Ui("PricePipe").Implements.Select(r => $"{r.Name}@{r.Module}"));
    }

    [SkippableFact]
    public void Interface_and_enum_members()
    {
        SkipIfUnavailable();
        var product = fixture.SampleShopUi.Symbols.Single(s => s.Id == "src/app/models/product.ts#Product");
        Assert.Equal(["productId: number", "name: string", "unitPrice: number", "stockQuantity: number"],
            product.Members.Select(m => $"{m.Name}: {m.Type}"));
        Assert.Equal("src/app/models/product.ts#Product.productId", product.Members[0].Id);

        var status = fixture.SampleShopUi.Symbols.Single(s => s.Name == "OrderStatus");
        Assert.Equal(["Pending", "Paid", "Shipped", "Cancelled"], status.Members.Select(m => m.Name));
        Assert.All(status.Members, m => Assert.Equal(FrontendMemberKind.EnumMember, m.Kind));
    }

    [SkippableFact]
    public void Edge_cases_without_node_modules_are_recognized_from_imports_with_medium_confidence()
    {
        SkipIfUnavailable();
        var edge = fixture.EdgeCases;
        Assert.Equal(
            [
                "ConfigDriven Component/Medium selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "MissingTemplate Component/Medium selector=adm-missing standalone=?(-) template=projects/admin/src/app/ng/missing.html styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "BothTemplates Component/Medium selector=adm-both standalone=true(Explicit) template=projects/admin/src/app/ng/both.html styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "ComputedSelector Component/Medium selector=- standalone=?(-) template=inline 24-24 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                // import * as ng from '@angular/core'; @ng.Directive(...)
                "NamespacedDirective Directive/Medium selector=[admNamespaced] standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "PlainService Injectable/Medium selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                // [...SHARED] is resolved to its array; ...unknownModules() is reported (FE123).
                "EdgeModule NgModule/Medium selector=- standalone=?(-) template=- styles=[] imports=[projects/admin/src/app/ng/edge-components.ts#ConfigDriven] providers=[projects/admin/src/app/ng/edge-components.ts#PlainService (useClass PlainService)] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "BrokenTemplate Component/Medium selector=adm-broken standalone=?(-) template=inline 6-6 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "UnknownThings Component/Medium selector=adm-unknown-things standalone=?(-) template=inline 16-20 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "Undeclared Component/Medium selector=adm-undeclared standalone=false(Explicit) template=inline 25-25 styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "WithLibraryImports Component/Medium selector=adm-library standalone=?(-) template=inline 29-29 styles=[] imports=[CommonModule@@angular/common] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "EdgeApi Injectable/Medium selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
                "Navigator Injectable/Medium selector=- standalone=?(-) template=- styles=[] imports=[] providers=[] declarations=[] exports=[] pipe=-/- providedIn=- exportAs=-",
            ],
            edge.Symbols.Where(s => s.Angular is not null).Select(Angular));

        // A decorator named Component from ./fake-decorators is not Angular's; the nested class is not a symbol.
        Assert.Null(edge.Symbols.Single(s => s.Name == "NotAngular").Angular);
        Assert.DoesNotContain(edge.Symbols, s => s.Name == "Nested");

        // Files compiled by two projects are listed once, with both.
        Assert.Equal(["admin", "shared-ui"], edge.Files.Single(f => f.Path == "projects/shared-ui/src/lib/button.ts").Projects);
        Assert.Equal(["projects/shared-ui/src/lib/button.ts#buttonLabel"], edge.Symbols.Where(s => s.File.StartsWith("projects/shared-ui", StringComparison.Ordinal)).Select(s => s.Id));
    }
}
