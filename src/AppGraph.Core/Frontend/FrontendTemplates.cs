namespace AppGraph.Core.Frontend;

/// <summary>Stage 7d: a component template, parsed with Angular's own compiler.</summary>
/// <param name="Path">The template file (<c>templateUrl</c>), or the component file for an inline template.</param>
/// <param name="StartLine">Inline templates: the line of the template literal (template lines are reported as file lines).</param>
/// <param name="Parsed">The template source was found and parsed; parse errors (FE140) are counted in <see cref="ErrorCount"/>.</param>
public sealed record FrontendTemplate(string Component, string Path, bool Inline, int? StartLine, bool Parsed, int ErrorCount);

/// <summary>
/// Stage 7d: elements of a component's template that are another component or a directive, decided like Angular does
/// (CSS-selector matching against the component's compilation scope). One entry per (component, target, element name).
/// </summary>
/// <param name="Target">The matched component/directive: a workspace symbol, or a library class (e.g. RouterLink).</param>
/// <param name="Element">The element name (<c>ng-template</c> for structural directives).</param>
/// <param name="Inputs">Inputs of the target bound on the element, with the target's input member when it is a workspace class.</param>
/// <param name="Outputs">Outputs of the target listened to on the element.</param>
/// <param name="Lines">Template lines (file lines) where the element appears.</param>
public sealed record TemplateUsage(
    string Component,
    SymbolReference Target,
    AngularKind Kind,
    string Element,
    IReadOnlyList<TemplateInputBinding> Inputs,
    IReadOnlyList<string> Outputs,
    IReadOnlyList<int> Lines);

/// <param name="MemberId">The target's input member (workspace classes), e.g. <c>…#ProductCard.product</c>; null for libraries.</param>
public sealed record TemplateInputBinding(string Name, string? MemberId);

/// <summary>Stage 7d: a template expression calling the component: <c>submit()</c>, or through a member: <c>selected.emit(...)</c>.</summary>
/// <param name="MemberId">The component member called (the method, or the member called through); null when the class has no such member.</param>
/// <param name="Trigger">The event that runs it (<c>click</c>, an output name like <c>selected</c>), or <c>binding</c> for
/// property bindings, interpolations and control-flow expressions.</param>
public sealed record TemplateCall(string Component, string Name, string? MemberId, string Trigger, IReadOnlyList<int> Lines);

/// <summary>Stage 7d: a pipe used in a template, resolved by name in the component's scope (null when not in scope: FE142).</summary>
public sealed record TemplatePipe(string Component, string Name, SymbolReference? Pipe, IReadOnlyList<int> Lines);
