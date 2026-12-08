namespace AppGraph.Core.Code;

/// <summary>A member of an analyzed type whose every declaration is generated code (e.g. in a generated partial part).</summary>
public sealed record ExcludedMember(string Id, string ProjectId, GeneratedCodeReason Reason, string Detail);
