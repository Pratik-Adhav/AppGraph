using Microsoft.CodeAnalysis;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// ID formats for code symbols. See <see cref="Core.Code.TypeNode.Id"/> for the documented contract.
/// </summary>
internal static class TypeIds
{
    public const string GlobalNamespaceName = "<global>";

    /// <summary>
    /// CLR metadata name of a named type's definition: <c>Ns.Sub.Outer`1+Inner`2</c>. This is the format of
    /// <c>Type.FullName</c> for definitions and the input of <c>Compilation.GetTypeByMetadataName</c>, so every ID
    /// can be resolved back to its symbol. Type arguments are never part of it (always the generic definition).
    /// </summary>
    /// <param name="solutionDirectory">
    /// Needed only for file-local types (and types nested in them): their stable discriminator is the declaring file's
    /// path relative to the solution directory. The compiler's own metadata name for them,
    /// <c>&lt;File&gt;F{checksum}__Name</c>, hashes the absolute path and therefore differs per machine.
    /// </param>
    public static string MetadataName(INamedTypeSymbol type, string? solutionDirectory = null)
    {
        type = type.OriginalDefinition;

        if (type.ContainingType is { } containing)
            return MetadataName(containing, solutionDirectory) + "+" + type.MetadataName;

        var own = type.MetadataName;
        if (type.IsFileLocal)
        {
            own = (type.Arity > 0 ? $"{type.Name}`{type.Arity}" : type.Name) + "@" + FileLocalPath(type, solutionDirectory);
        }

        var ns = NamespaceName(type.ContainingNamespace);
        return ns.Length == 0 ? own : ns + "." + own;
    }

    /// <summary>
    /// For a file-local type or anything nested in one: the declaring file relative to the solution directory.
    /// Null for ordinary types.
    /// </summary>
    public static string? FileLocalSuffix(INamedTypeSymbol type, string solutionDirectory)
    {
        var outermost = type.OriginalDefinition;
        while (outermost.ContainingType is { } parent)
            outermost = parent;
        return outermost.IsFileLocal ? FileLocalPath(outermost, solutionDirectory) : null;
    }

    private static string FileLocalPath(INamedTypeSymbol fileLocalType, string? solutionDirectory)
    {
        if (solutionDirectory is null)
            throw new InvalidOperationException($"File-local type '{fileLocalType.Name}' needs the solution directory for its ID.");
        var path = fileLocalType.DeclaringSyntaxReferences.FirstOrDefault()?.SyntaxTree.FilePath
                   ?? throw new InvalidOperationException($"File-local type '{fileLocalType.Name}' has no declaration.");
        return AppGraph.Discovery.PathUtil.ToId(solutionDirectory, Path.GetFullPath(path));
    }

    /// <summary>Exact namespace + name check, without building a metadata name (safe for any type).</summary>
    public static bool IsType(INamedTypeSymbol type, string ns, string name)
        => type.ContainingType is null && type.MetadataName == name && NamespaceName(type.ContainingNamespace) == ns;

    /// <summary>Dotted namespace name built from unescaped segment names; empty for the global namespace.</summary>
    public static string NamespaceName(INamespaceSymbol? ns)
    {
        var parts = new Stack<string>();
        for (var current = ns; current is { IsGlobalNamespace: false }; current = current.ContainingNamespace)
            parts.Push(current.Name);
        return string.Join('.', parts);
    }

    public static string TypeId(string projectId, string metadataName) => $"{projectId}|{metadataName}";

    public static string NamespaceId(string projectId, string namespaceName)
        => $"{projectId}|{(namespaceName.Length == 0 ? GlobalNamespaceName : namespaceName)}";

    /// <summary><c>Outer&lt;T&gt;.Inner</c>: containing types and type parameters, no namespace.</summary>
    public static readonly SymbolDisplayFormat DeclarationDisplay = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>Member signature without containing type: <c>GetByIdAsync(int)</c>, <c>this[int]</c>, <c>ProductRepository(IDbConnectionFactory)</c>.</summary>
    public static readonly SymbolDisplayFormat MemberDisplay = new(
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeExplicitInterface,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeParamsRefOut,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>Like <see cref="ReferenceDisplay"/>, plus nullable reference annotations (<c>Product?</c>).</summary>
    public static readonly SymbolDisplayFormat TypeWithNullabilityDisplay = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes
                              | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary><c>Ns.IRepository&lt;Ns.Product, int&gt;</c>: fully qualified (no global::), keywords for special types.</summary>
    public static readonly SymbolDisplayFormat ReferenceDisplay = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);
}
