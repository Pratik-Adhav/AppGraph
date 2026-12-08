namespace AppGraph.Core.Code;

public enum MemberKind
{
    /// <summary>Ordinary method, including explicit interface implementations and the top-level-statements entry point.</summary>
    Method,

    /// <summary>Instance or static constructor (see <see cref="MemberNode.IsStatic"/>), including record primary constructors.</summary>
    Constructor,

    Destructor,

    /// <summary>User-defined operator (<c>operator +</c>, <c>operator ==</c>, ...).</summary>
    Operator,

    /// <summary>User-defined implicit/explicit conversion operator.</summary>
    Conversion,

    /// <summary>Property, including record positional properties.</summary>
    Property,

    Indexer,

    /// <summary>Local function (see <see cref="MemberNode.ContainingMemberId"/>).</summary>
    LocalFunction,
}
