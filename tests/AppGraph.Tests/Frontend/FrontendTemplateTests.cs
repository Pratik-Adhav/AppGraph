using AppGraph.Core.Frontend;

namespace AppGraph.Tests.Frontend;

/// <summary>Stage 7d: templates of fixtures/SampleShop/ui and fixtures/FrontendEdgeCases, parsed with Angular's compiler.</summary>
[Collection(FrontendCollection.Name)]
public class FrontendTemplateTests(FrontendFixture fixture)
{
    private void SkipIfUnavailable() => Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

    private static string Short(string? id) => id is null ? "-" : id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;

    private static string Ref(SymbolReference? r) => r is null ? "-" : r.SymbolId is not null ? Short(r.SymbolId) : $"{r.Name}@{r.Module}";

    [SkippableFact]
    public void Templates_inline_and_external()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "AdminDashboard src/app/admin/admin-dashboard.ts inline@7",
                "AdminOrders src/app/admin/admin-orders.ts inline@5",
                "App src/app/app.html",
                "LegacyBanner src/app/legacy/legacy-banner.ts inline@8",
                "NotFound src/app/not-found.ts inline@5",
                "PlaceOrder src/app/orders/place-order.html",
                "ProductCard src/app/products/product-card.ts inline@11",
                "ProductDetail src/app/products/product-detail.html",
                "ProductList src/app/products/product-list.html",
                "QuantityPicker src/app/shared/quantity-picker.ts inline@6",
                "RecentlyViewed src/app/shared/recently-viewed.ts inline@8",
            ],
            fixture.SampleShopUi.Templates.Select(t => $"{Short(t.Component)} {t.Path}{(t.Inline ? $" inline@{t.StartLine}" : "")}"));
        Assert.All(fixture.SampleShopUi.Templates, t => Assert.Equal((true, 0), (t.Parsed, t.ErrorCount)));
    }

    [SkippableFact]
    public void Elements_are_matched_to_components_and_directives_by_selector_in_scope()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "AdminDashboard -> RouterLink@@angular/router Directive <a> inputs[routerLink] outputs[] lines 9",
                "AdminDashboard -> RouterOutlet@@angular/router Directive <router-outlet> inputs[] outputs[] lines 11",
                // RouterLink / RouterOutlet: read from the library's .d.ts metadata (ɵdir).
                "App -> RouterLink@@angular/router Directive <a> inputs[routerLink] outputs[] lines 2",
                "App -> RouterOutlet@@angular/router Directive <router-outlet> inputs[] outputs[] lines 3",
                // *ngIf: a structural directive on the implicit <ng-template>, in scope through LegacyModule's CommonModule
                // (expanded from CommonModule's .d.ts metadata, ɵmod).
                "LegacyBanner -> NgIf@@angular/common Directive <ng-template> inputs[ngIf] outputs[] lines 8",
                // [(value)] binds the model() input and listens to its valueChange output.
                "PlaceOrder -> QuantityPicker Component <app-quantity-picker> inputs[max=QuantityPicker.max, value=QuantityPicker.value] outputs[valueChange] lines 2",
                // An attribute selector ([appHighlight]) on a plain element.
                "ProductCard -> HighlightDirective Directive <div> inputs[] outputs[] lines 12",
                "ProductDetail -> RouterLink@@angular/router Directive <a> inputs[routerLink] outputs[] lines 4",
                "ProductList -> ProductCard Component <app-product-card> inputs[product=ProductCard.product] outputs[selected] lines 3",
                "RecentlyViewed -> RouterLink@@angular/router Directive <a> inputs[routerLink] outputs[] lines 8",
            ],
            fixture.SampleShopUi.TemplateUsages.Select(u =>
                $"{Short(u.Component)} -> {Ref(u.Target)} {u.Kind} <{u.Element}> inputs[{string.Join(", ", u.Inputs.Select(i => i.MemberId is null ? i.Name : $"{i.Name}={Short(i.MemberId)}"))}] " +
                $"outputs[{string.Join(", ", u.Outputs)}] lines {string.Join(",", u.Lines)}"));
    }

    [SkippableFact]
    public void Template_calls_and_pipes()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "AdminDashboard openOrders -> AdminDashboard.openOrders on click lines 10",
                "PlaceOrder submit -> PlaceOrder.submit on click lines 3",
                // A call through a member: the template emits the `selected` output.
                "ProductCard selected.emit -> ProductCard.selected on click lines 15",
                // (selected)="open($event)" on <app-product-card>: triggered by the child's output.
                "ProductList open -> ProductList.open on selected lines 3",
                "QuantityPicker change -> QuantityPicker.change on click lines 7,9",
            ],
            fixture.SampleShopUi.TemplateCalls.Select(c => $"{Short(c.Component)} {c.Name} -> {Short(c.MemberId)} on {c.Trigger} lines {string.Join(",", c.Lines)}"));

        // Signal reads such as value() and product() are not calls of methods; @for's `item` is a template local.
        Assert.DoesNotContain(fixture.SampleShopUi.TemplateCalls, c => c.Name is "value" or "product" or "item");

        Assert.Equal(
            [
                "LegacyBanner uppercase UpperCasePipe@@angular/common lines 8",
                "ProductCard currency CurrencyPipe@@angular/common lines 14",
                "ProductDetail currency CurrencyPipe@@angular/common lines 3",
                "ProductList price PricePipe lines 4",
            ],
            fixture.SampleShopUi.TemplatePipes.Select(p => $"{Short(p.Component)} {p.Name} {Ref(p.Pipe)} lines {string.Join(",", p.Lines)}"));
    }

    [SkippableFact]
    public void RouterLinks_are_resolved_against_the_rendering_route()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                // routerLink="orders" in AdminDashboard, which route:/admin#2 renders at /admin.
                "AdminDashboard /admin/orders -> route:/admin/orders Matched line 9",
                "App /products -> route:/products Matched line 2",
                "ProductDetail /orders/new/{product.productId} -> route:/orders/new/:productId Matched line 4",
                // Rendered by no route: relative, not resolved (FE134).
                "RecentlyViewed details -> - Relative line 8",
            ],
            fixture.SampleShopUi.Navigations.Where(n => n.Method == "routerLink").Select(n => $"{Short(n.From)} {n.Pattern} -> {n.RouteId ?? "-"} {n.Resolution} line {n.Line}"));
    }

    [SkippableFact]
    public void Legacy_module_component_gets_its_scope_from_the_ngmodule()
    {
        SkipIfUnavailable();
        // LegacyBanner (standalone: false) is declared by LegacyModule: no FE144 for it, and nothing unknown in its template.
        Assert.DoesNotContain(fixture.SampleShopUi.Diagnostics, d => d.Message.Contains("LegacyBanner", StringComparison.Ordinal));
        Assert.Contains(fixture.SampleShopUi.Templates, t => Short(t.Component) == "LegacyBanner" && t.Parsed);
    }

    [SkippableFact]
    public void Edge_case_templates()
    {
        SkipIfUnavailable();
        var edge = fixture.EdgeCases;
        Assert.Equal(
            [
                "BothTemplates parsed errors=0", "ComputedSelector parsed errors=0", "MissingTemplate not found errors=0",
                "BrokenTemplate parsed errors=1", "Undeclared parsed errors=0", "UnknownThings parsed errors=0", "WithLibraryImports parsed errors=0",
            ],
            edge.Templates.Select(t => $"{Short(t.Component)} {(t.Parsed ? "parsed" : "not found")} errors={t.ErrorCount}"));
        // The routerLink without RouterLink is not a navigation; the unknown pipe is recorded without a target.
        Assert.DoesNotContain(edge.Navigations, n => n.Method == "routerLink");
        Assert.Equal(["UnknownThings nopipe -"], edge.TemplatePipes.Select(p => $"{Short(p.Component)} {p.Name} {Ref(p.Pipe)}"));
    }
}
