namespace AppGraph.Core.Code;

/// <summary>
/// Declared accessibility. A declaration without a modifier is reported with its C# default (Internal/Private).
/// </summary>
public enum DeclaredAccessibility
{
    Public,
    Internal,
    Protected,
    ProtectedInternal,
    PrivateProtected,
    Private,

    /// <summary>Accessibility does not apply (local functions).</summary>
    NotApplicable,
}
