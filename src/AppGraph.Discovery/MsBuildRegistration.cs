using Microsoft.Build.Locator;

namespace AppGraph.Discovery;

/// <summary>
/// Registers the .NET SDK's MSBuild with this process via MSBuildLocator.
/// </summary>
/// <remarks>
/// <para>
/// WHY THIS MUST RUN FIRST (the JIT issue): MSBuildLocator works by hooking assembly resolution so that
/// <c>Microsoft.Build*.dll</c> is loaded from the SDK directory. The runtime loads an assembly the first time
/// the JIT compiles a method whose IL references a type from it, not when the line of code executes. So if a
/// method calls <see cref="EnsureRegistered"/> and then uses, say, <c>ProjectCollection</c> in its own body,
/// the JIT has already tried to load Microsoft.Build while compiling that method, before the registration
/// line ever ran. The load then fails (or picks up the wrong copy), and that cannot be fixed afterwards.
/// </para>
/// <para>
/// Rules followed in this codebase:
/// (1) this class references only Microsoft.Build.Locator types;
/// (2) the public entry point <see cref="SolutionDiscovery"/> has no MSBuild/Roslyn-workspace types in any
///     signature, field, or method body, and calls into the MSBuild-using code through a
///     <c>[MethodImpl(NoInlining)]</c> boundary after registering;
/// (3) Microsoft.Build is referenced with ExcludeAssets=runtime so no copy exists in bin/.
/// </para>
/// </remarks>
public static class MsBuildRegistration
{
    private static readonly object Gate = new();

    /// <summary>Description of the registered MSBuild instance, e.g. "10.0.100 at /usr/local/share/dotnet/sdk/10.0.100/".</summary>
    public static string? RegisteredInstance { get; private set; }

    public static void EnsureRegistered()
    {
        lock (Gate)
        {
            if (MSBuildLocator.IsRegistered)
                return;

            // MSBuild from a newer SDK cannot run on an older runtime (SDK 10's MSBuild needs the .NET 10 runtime),
            // so pick the highest SDK whose major version does not exceed the runtime we are running on.
            var runtimeMajor = Environment.Version.Major;
            var instances = MSBuildLocator.QueryVisualStudioInstances(
                    new VisualStudioInstanceQueryOptions { DiscoveryTypes = DiscoveryType.DotNetSdk })
                .ToList();

            var chosen = instances
                .Where(i => i.Version.Major <= runtimeMajor)
                .OrderByDescending(i => i.Version)
                .FirstOrDefault();

            if (chosen is null)
            {
                var found = instances.Count == 0
                    ? "none"
                    : string.Join(", ", instances.Select(i => $"{i.Version} ({i.MSBuildPath})"));
                throw new InvalidOperationException(
                    $"No .NET SDK compatible with runtime {Environment.Version} was found. SDKs found: {found}.");
            }

            MSBuildLocator.RegisterInstance(chosen);
            RegisteredInstance = $"{chosen.Version} at {chosen.MSBuildPath}";
        }
    }
}
