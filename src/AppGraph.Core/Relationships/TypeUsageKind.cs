namespace AppGraph.Core.Relationships;

/// <summary>How one type uses another.</summary>
public enum TypeUsageKind
{
    // Declarations
    Field,
    Property,
    Parameter,
    ReturnType,
    ConstructorParameter,

    /// <summary>
    /// Parameter of a public instance constructor of a non-record class, whose type is a class or interface (excluding
    /// string/object/delegates): the constructor-injection pattern. Used instead of <see cref="ConstructorParameter"/>.
    /// </summary>
    ConstructorInjection,
    Attribute,

    // Bodies
    Local,
    ObjectCreation,
    StaticMemberAccess,
    TypeArgument,
    Cast,
    TypeCheck,
    TypeOf,
    Catch,
}
