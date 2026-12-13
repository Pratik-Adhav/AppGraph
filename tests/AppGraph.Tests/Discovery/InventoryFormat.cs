using AppGraph.Core.Inventory;

namespace AppGraph.Tests.Discovery;

/// <summary>Compact string forms so collection asserts show readable diffs.</summary>
internal static class InventoryFormat
{
    public static string Ref(ProjectReference r) => $"{r.ProjectId} [{string.Join(";", r.TargetFrameworks)}]";

    public static string Pkg(PackageReference p) => $"{p.Name} {p.Version ?? "<none>"} [{string.Join(";", p.TargetFrameworks)}]";

    public static List<string> Refs(InventoryProject p) => p.ProjectReferences.Select(Ref).ToList();

    public static List<string> Pkgs(InventoryProject p) => p.PackageReferences.Select(Pkg).ToList();
}
