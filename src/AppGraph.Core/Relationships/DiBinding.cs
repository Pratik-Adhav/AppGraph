using AppGraph.Core.Code;

namespace AppGraph.Core.Relationships;

public enum ServiceLifetime
{
    Singleton,
    Scoped,
    Transient,
}

public enum ImplementationKind
{
    /// <summary>Implementation type known: <c>AddScoped&lt;IS, Impl&gt;()</c>, <c>AddScoped&lt;Impl&gt;()</c>, <c>AddScoped(typeof(IS), typeof(Impl))</c>.</summary>
    Type,

    /// <summary>A pre-built instance: <c>AddSingleton&lt;IS&gt;(new Impl())</c>. Implementation = the instance expression's static type.</summary>
    Instance,

    /// <summary>A factory delegate. Implementation is known only for <c>Add*&lt;IS, Impl&gt;(factory)</c>; otherwise null (not guessed).</summary>
    Factory,
}

/// <summary>A DI registration found via the semantic model (any method, not only Program.cs/Startup).</summary>
/// <param name="Implementation">Null when it cannot be known statically (factory without an implementation type argument).</param>
/// <param name="RegistrationMethod">Documentation ID of the bound registration method, e.g. <c>M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped``2(...)</c>.</param>
/// <param name="IsTryAdd"><c>TryAdd*</c>: only registers if the service is not registered yet.</param>
/// <param name="ServiceKey">Keyed registrations (<c>AddKeyed*</c>): the key's constant value as text, or "&lt;non-constant&gt;".</param>
/// <param name="RegisteredInId">The member (or type, for initializers) containing the registration call.</param>
public sealed record DiBinding(
    ServiceLifetime Lifetime,
    TypeRef Service,
    TypeRef? Implementation,
    ImplementationKind ImplementationKind,
    string RegistrationMethod,
    bool IsTryAdd,
    string? ServiceKey,
    string RegisteredInId,
    SourceLocation Location,
    IReadOnlyList<string> TargetFrameworks);
