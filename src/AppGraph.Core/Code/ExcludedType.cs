namespace AppGraph.Core.Code;

/// <summary>A type found in a compilation but excluded because every declaration of it is generated code.</summary>
/// <param name="Reason">Which generated-code rule matched (see <see cref="GeneratedCodeReason"/>).</param>
public sealed record ExcludedType(string Id, string ProjectId, GeneratedCodeReason Reason, string Detail);
