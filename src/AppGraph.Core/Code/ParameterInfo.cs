namespace AppGraph.Core.Code;

/// <param name="Type">Fully qualified type as declared, with nullable annotations, e.g. <c>System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Product?&gt;</c>.</param>
/// <param name="RefKind">"", "ref", "out", "in", or "ref readonly".</param>
/// <param name="IsParams">Declared with <c>params</c>.</param>
/// <param name="IsOptional">Has a default value.</param>
/// <param name="IsThis">The <c>this</c> parameter of an extension method.</param>
public sealed record ParameterInfo(string Name, string Type, string RefKind, bool IsParams, bool IsOptional, bool IsThis);
