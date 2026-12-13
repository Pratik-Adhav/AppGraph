namespace AppGraph.Core.Inventory;

/// <summary>Why a solution entry was not analyzed.</summary>
public enum SkipReason
{
    /// <summary>The solution references a project file that does not exist.</summary>
    FileNotFound,

    /// <summary>The project file is not well-formed MSBuild XML.</summary>
    InvalidProjectFile,

    /// <summary>A C# project in the legacy (non-SDK-style) format.</summary>
    LegacyNonSdkProject,

    /// <summary>A shared project (<c>.shproj</c>).</summary>
    SharedProject,

    /// <summary>A SQL Server database project (<c>.sqlproj</c>).</summary>
    SqlProject,

    /// <summary>A Web Site project (folder-based, no project file).</summary>
    WebSiteProject,

    /// <summary>Any other project type (e.g. .vbproj, .fsproj, .vcxproj).</summary>
    UnsupportedProjectType,
}
