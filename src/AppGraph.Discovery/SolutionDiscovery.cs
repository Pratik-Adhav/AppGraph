using System.Runtime.CompilerServices;
using AppGraph.Core.Inventory;


namespace AppGraph.Discovery;

/// <summary>
/// Layer 1 entry point. Safe to call without registering MSBuild first: this type contains no MSBuild or
/// Roslyn-workspace types (see <see cref="MsBuildRegistration"/> for why that matters).
/// </summary>
public static class SolutionDiscovery
{
    /// <summary>Builds the project inventory for a <c>.sln</c> or <c>.slnx</c> file.</summary>
    /// <exception cref="FileNotFoundException">The solution file does not exist.</exception>
    /// <exception cref="ArgumentException">The file is not a .sln or .slnx.</exception>
    public static async Task<ProjectInventory> DiscoverAsync(string solutionPath, CancellationToken cancellationToken = default)
    {
        using var loaded = await LoadAsync(solutionPath, cancellationToken);
        return loaded.Inventory;
    }

    /// <summary>
    /// Like <see cref="DiscoverAsync"/>, but keeps the Roslyn workspace alive for later layers (one design-time build
    /// per run). Dispose the result when done.
    /// </summary>
    public static Task<LoadedSolution> LoadAsync(string solutionPath, CancellationToken cancellationToken = default)
    {
        MsBuildRegistration.EnsureRegistered();
        return RunEngine(solutionPath, cancellationToken);
    }

    // NoInlining: keeps DiscoveryEngine's MSBuild-referencing IL out of this method, so the JIT cannot
    // load Microsoft.Build before EnsureRegistered() above has executed.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Task<LoadedSolution> RunEngine(string solutionPath, CancellationToken cancellationToken)
        => DiscoveryEngine.RunAsync(solutionPath, cancellationToken);
}
