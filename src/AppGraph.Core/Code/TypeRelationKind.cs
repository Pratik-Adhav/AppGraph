namespace AppGraph.Core.Code;

public enum TypeRelationKind
{
    /// <summary>The type's base class (classes/records only).</summary>
    BaseType,

    /// <summary>A directly implemented interface (or a base interface, for interfaces).</summary>
    Interface,
}
