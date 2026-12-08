namespace AppGraph.Core.Api;

public enum Confidence
{
    /// <summary>Structural evidence: base type, attribute, DI registration, data-access calls, or derived from High evidence.</summary>
    High,

    /// <summary>Naming convention only (e.g. a class named *Repository). Treat as a hint.</summary>
    Low,
}
