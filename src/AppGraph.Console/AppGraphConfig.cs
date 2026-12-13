using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppGraph.ConsoleHost;

/// <summary>
/// What to scan, from <c>appgraph.json</c> (found in the current folder or a parent folder, else next to AppGraph) and
/// command-line options, which override the file. Relative paths are relative to the file's folder (or to the current folder
/// when there is no file), so results always land in the same place wherever AppGraph is started from.
/// </summary>
/// <param name="Solution">The .NET solution (.sln or .slnx). Required to scan.</param>
/// <param name="Frontend">The Angular workspace folder (the one with angular.json); null = no frontend.</param>
/// <param name="FrontendConfiguration">The build configuration whose environment file decides the API base URL.</param>
/// <param name="Database">SQL Server connection string, without the password; null = no database.</param>
/// <param name="PasswordVariable">Environment variable holding the database password.</param>
/// <param name="Output">Folder for scan results (one sub-folder per scan).</param>
public sealed record AppGraphConfig(
    string? Solution = null,
    string? Frontend = null,
    string FrontendConfiguration = "development",
    string? Database = null,
    string PasswordVariable = "APPGRAPH_SQL_PASSWORD",
    string Output = "out")
{
    public const string FileName = "appgraph.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // a misspelled setting is an error, not silently ignored
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>The config file this came from; null when none was found.</summary>
    [JsonIgnore]
    public string? SourceFile { get; init; }

    /// <summary>The folder relative paths are resolved against.</summary>
    [JsonIgnore]
    public string BaseDirectory { get; init; } = Directory.GetCurrentDirectory();

    [JsonIgnore]
    public string? SolutionPath => Resolve(Solution);

    [JsonIgnore]
    public string? FrontendPath => Resolve(Frontend);

    [JsonIgnore]
    public string OutputPath => Resolve(Output)!;

    private string? Resolve(string? path)
        => string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(BaseDirectory, path));

    /// <summary>
    /// The config file: <paramref name="explicitPath"/>, else appgraph.json in <paramref name="startDirectory"/> or a parent
    /// folder, else next to the AppGraph installation (the repository). Returns the defaults when there is none.
    /// </summary>
    /// <exception cref="ConfigException">The file is missing (explicit path), not valid JSON, or has an unknown setting.</exception>
    public static AppGraphConfig Load(string? explicitPath, string startDirectory)
    {
        var path = explicitPath is not null ? Path.GetFullPath(explicitPath, startDirectory) : Find(startDirectory) ?? Find(AppContext.BaseDirectory);
        if (path is null)
            return new AppGraphConfig { BaseDirectory = startDirectory };
        if (!File.Exists(path))
            throw new ConfigException($"Config file '{path}' does not exist.");

        AppGraphConfig? config;
        try
        {
            config = JsonSerializer.Deserialize<AppGraphConfig>(File.ReadAllText(path), Json);
        }
        catch (JsonException e)
        {
            var where = e.LineNumber is { } line ? $" (line {line + 1})" : "";
            throw new ConfigException($"{path}{where} is not a valid AppGraph config: {e.Message.Split(" Path:")[0]}");
        }
        return (config ?? new AppGraphConfig()) with { SourceFile = path, BaseDirectory = Path.GetDirectoryName(path)! };
    }

    private static string? Find(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, FileName);
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    /// <summary>Command-line options override the file. <c>--no-db</c> / <c>--no-frontend</c> switch a part off.</summary>
    public AppGraphConfig With(GlobalOptions o)
    {
        var cwd = Directory.GetCurrentDirectory();
        // Paths given on the command line are relative to where the command runs, not to the config file.
        string? FromCommandLine(string? value) => value is null ? null : Path.GetFullPath(value, cwd);
        return this with
        {
            Solution = FromCommandLine(o.Solution) ?? Solution,
            Frontend = o.NoFrontend ? null : FromCommandLine(o.Frontend) ?? Frontend,
            FrontendConfiguration = o.FrontendConfiguration ?? FrontendConfiguration,
            Database = o.NoDatabase ? null : o.Database ?? Database,
            PasswordVariable = o.PasswordVariable ?? PasswordVariable,
            Output = FromCommandLine(o.Output) ?? Output,
        };
    }

    /// <summary>Problems that prevent a scan, as sentences with the fix.</summary>
    public IReadOnlyList<string> ProblemsForScan()
    {
        var problems = new List<string>();
        if (SolutionPath is null)
            problems.Add("No solution is configured. Run './appgraph init --solution <path to .sln>' or pass --solution <path>.");
        else if (!File.Exists(SolutionPath))
            problems.Add($"The solution '{SolutionPath}' does not exist. Fix \"solution\" in {SourceFile ?? "appgraph.json"} or pass --solution <path>.");
        if (FrontendPath is { } fe && !File.Exists(Path.Combine(fe, "angular.json")))
            problems.Add($"The frontend '{fe}' has no angular.json. Point \"frontend\" at the Angular workspace folder, or pass --no-frontend.");
        return problems;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json) + "\n";
}

public sealed class ConfigException(string message) : Exception(message);

/// <summary>Options shared by every command (read before the command's own options).</summary>
public sealed record GlobalOptions(
    string? ConfigFile = null,
    string? Solution = null,
    string? Frontend = null,
    string? FrontendConfiguration = null,
    string? Database = null,
    string? PasswordVariable = null,
    string? Output = null,
    bool NoDatabase = false,
    bool NoFrontend = false,
    bool Verbose = false)
{
    private static readonly string[] ValueOptions = ["--config", "--solution", "--frontend", "--configuration", "--db", "--password-variable", "--output"];

    /// <summary>Removes the global options from <paramref name="args"/>; returns them and the remaining arguments.</summary>
    /// <exception cref="ConfigException">An option that needs a value has none.</exception>
    public static (GlobalOptions Options, string[] Arguments) Parse(string[] args)
    {
        var o = new GlobalOptions();
        var rest = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (ValueOptions.Contains(a))
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ConfigException($"{a} needs a value.");
                var v = args[++i];
                o = a switch
                {
                    "--config" => o with { ConfigFile = v },
                    "--solution" => o with { Solution = v },
                    "--frontend" => o with { Frontend = v },
                    "--configuration" => o with { FrontendConfiguration = v },
                    "--db" => o with { Database = v },
                    "--password-variable" => o with { PasswordVariable = v },
                    _ => o with { Output = v },
                };
            }
            else if (a == "--no-db") o = o with { NoDatabase = true };
            else if (a == "--no-frontend") o = o with { NoFrontend = true };
            else if (a is "--verbose" or "-v") o = o with { Verbose = true };
            else rest.Add(a);
        }
        return (o, rest.ToArray());
    }
}
