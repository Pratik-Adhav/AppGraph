namespace AppGraph.Core.Code;

/// <summary>A type declared in solution source code (partial declarations merged into one node).</summary>
/// <param name="Id">
/// <c>{ProjectId}|{MetadataName}</c>. MetadataName is the CLR metadata name (<c>Type.FullName</c> style): namespace
/// + '.' + name; generic arity as <c>`N</c>; nested types joined with '+'. Example:
/// <c>src/Lib/Lib.csproj|Lib.Outer`1+Inner`2</c>. File-local types use <c>{Namespace}.{Name}@{relative file}</c>
/// instead, because the compiler's metadata name for them embeds a checksum of the absolute file path.
/// </param>
/// <param name="MetadataName">The metadata-name part of <see cref="Id"/>.</param>
/// <param name="Name">Simple name without arity, e.g. <c>IRepository</c>.</param>
/// <param name="DisplayName">C# name with type parameters and containing types, e.g. <c>Outer&lt;T&gt;.Inner</c>.</param>
/// <param name="Namespace">Containing namespace, empty string for the global namespace.</param>
/// <param name="NamespaceId">ID of the <see cref="NamespaceNode"/>.</param>
/// <param name="ContainingTypeId">For nested types, the ID of the containing type.</param>
/// <param name="TypeParameters">Type parameter names in declaration order (own parameters only, not the containing type's).</param>
/// <param name="IsPartial">Any declaration of the type carries the <c>partial</c> modifier.</param>
/// <param name="IsAbstract">Declared <c>abstract</c> (classes and records only; interfaces are not flagged).</param>
/// <param name="IsSealed">Declared <c>sealed</c> (classes and records only; structs/enums are implicitly sealed and not flagged).</param>
/// <param name="IsStatic">Declared <c>static</c> (classes only).</param>
/// <param name="IsImplicitlyDeclared">Synthesized by the compiler from user code, e.g. <c>Program</c> for top-level statements.</param>
/// <param name="Locations">Non-generated declarations, ordered by path then line.</param>
/// <param name="TargetFrameworks">TFMs in which the type exists, in the project's declared order.</param>
public sealed record TypeNode(
    string Id,
    string ProjectId,
    string MetadataName,
    string Name,
    string DisplayName,
    TypeKind Kind,
    DeclaredAccessibility Accessibility,
    string Namespace,
    string NamespaceId,
    string? ContainingTypeId,
    IReadOnlyList<string> TypeParameters,
    bool IsPartial,
    bool IsAbstract,
    bool IsSealed,
    bool IsStatic,
    bool IsImplicitlyDeclared,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks);
