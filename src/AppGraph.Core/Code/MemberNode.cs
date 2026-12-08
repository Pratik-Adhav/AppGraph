namespace AppGraph.Core.Code;

/// <summary>A method, constructor, property, ... declared in solution source code.</summary>
/// <param name="Id">
/// <c>{ProjectId}|{DocumentationId}</c>, e.g. <c>src/Data/Data.csproj|M:Data.Repo.GetByIdAsync(System.Int32)</c>.
/// Members of file-local types get <c>@{relative file}</c> appended (their documentation IDs are not file-unique).
/// Local functions: <c>{ContainingMemberId}::{Name}({parameter type IDs})</c>, plus <c>#N</c> (N ≥ 2, source order) when a
/// containing member has several local functions with the same name and parameter types.
/// </param>
/// <param name="DocumentationId">Roslyn documentation-comment ID (null for local functions).</param>
/// <param name="ContainingMemberId">For local functions: the member (or outer local function) that declares it.</param>
/// <param name="Name">Metadata name: <c>GetByIdAsync</c>, <c>.ctor</c>, <c>.cctor</c>, <c>op_Addition</c>, <c>this[]</c>, <c>&lt;Main&gt;$</c>.</param>
/// <param name="DisplaySignature">C# signature without containing type, e.g. <c>GetByIdAsync(int)</c>, <c>Order(int, int)</c>.</param>
/// <param name="ReturnType">Method return type / property type, fully qualified with nullable annotations; null for constructors and destructors.</param>
/// <param name="TypeParameters">The member's own type parameters (generic methods).</param>
/// <param name="IsAbstract">Roslyn semantics: interface members without a body are abstract.</param>
/// <param name="IsVirtual">Declared <c>virtual</c> (interface members are not flagged virtual).</param>
/// <param name="IsSealed"><c>sealed override</c>.</param>
/// <param name="IsPartial">Partial method/property; <see cref="Locations"/> holds both definition and implementation parts.</param>
/// <param name="IsImplicitlyDeclared">Synthesized from user code: top-level-statements entry point (<c>&lt;Main&gt;$</c>).</param>
/// <param name="Getter">Property/indexer getter; null when absent or not a property.</param>
/// <param name="Setter">Property/indexer setter; null when absent or not a property.</param>
/// <param name="ImplementedInterfaceMembers">Interface members this member implements (implicitly or explicitly), sorted by documentation ID.</param>
/// <param name="OverriddenMember">The member this one overrides, if any.</param>
/// <param name="Locations">Non-generated declarations, ordered by path then line.</param>
/// <param name="TargetFrameworks">TFMs in which the member exists.</param>
public sealed record MemberNode(
    string Id,
    string ProjectId,
    string ContainingTypeId,
    string? ContainingMemberId,
    string? DocumentationId,
    MemberKind Kind,
    string Name,
    string DisplaySignature,
    string? ReturnType,
    IReadOnlyList<ParameterInfo> Parameters,
    IReadOnlyList<string> TypeParameters,
    DeclaredAccessibility Accessibility,
    bool IsStatic,
    bool IsAsync,
    bool IsAbstract,
    bool IsVirtual,
    bool IsOverride,
    bool IsSealed,
    bool IsExtensionMethod,
    bool IsPartial,
    bool IsImplicitlyDeclared,
    AccessorInfo? Getter,
    AccessorInfo? Setter,
    IReadOnlyList<MemberReference> ImplementedInterfaceMembers,
    MemberReference? OverriddenMember,
    IReadOnlyList<SourceLocation> Locations,
    IReadOnlyList<string> TargetFrameworks);
