using AppGraph.Discovery;

namespace AppGraph.Tests.Discovery;

public class PathUtilTests
{
    [Fact]
    public void Canonicalize_restores_on_disk_casing_and_resolves_dot_segments()
    {
        if (!PathUtil.CaseInsensitiveFileSystem)
            return; // Linux: paths are case-sensitive, so a differently-cased path is a different file.

        var root = Directory.CreateTempSubdirectory("appgraph-path-").FullName;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, "MixedCase", "Proj")).FullName;
            var file = Path.Combine(folder, "My.Project.csproj");
            File.WriteAllText(file, "<Project />");

            var mangled = Path.Combine(root, "mixedcase", "other", "..", "PROJ", "my.project.CSPROJ");

            Assert.Equal(PathUtil.Canonicalize(file), PathUtil.Canonicalize(mangled));
            Assert.EndsWith(Path.Combine("MixedCase", "Proj", "My.Project.csproj"), PathUtil.Canonicalize(mangled));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Canonicalize_keeps_missing_segments_as_written()
    {
        var path = Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid(), "Ghost.csproj");
        Assert.EndsWith(Path.Combine(Path.GetFileName(Path.GetDirectoryName(path)!), "Ghost.csproj"), PathUtil.Canonicalize(path));
    }

    [Fact]
    public void ToId_is_relative_and_forward_slashed()
    {
        var solutionDir = Path.Combine(Path.GetTempPath(), "sln");
        Assert.Equal("src/A/A.csproj", PathUtil.ToId(solutionDir, Path.Combine(solutionDir, "src", "A", "A.csproj")));
        Assert.Equal("../outside/B.csproj", PathUtil.ToId(solutionDir, Path.Combine(Path.GetTempPath(), "outside", "B.csproj")));
    }

    [Fact]
    public void FromMSBuild_converts_backslashes_off_windows()
    {
        var expected = OperatingSystem.IsWindows() ? @"obj\Debug\" : "obj/Debug/";
        Assert.Equal(expected, PathUtil.FromMSBuild(@"obj\Debug\"));
    }
}
