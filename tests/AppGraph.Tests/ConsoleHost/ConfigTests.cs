using AppGraph.ConsoleHost;

namespace AppGraph.Tests.ConsoleHost;

/// <summary>Stage 7i ease of use: appgraph.json, command-line options and the database password.</summary>
public sealed class ConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("appgraph-config-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void Found_in_a_parent_folder_with_paths_relative_to_the_file()
    {
        var file = Write("work/appgraph.json", """
            {
              // comments and trailing commas are allowed
              "solution": "api/Shop.sln",
              "frontend": "../ui",
              "database": "Server=db;Database=Shop;User Id=reader",
            }
            """);
        var nested = Directory.CreateDirectory(Path.Combine(_root, "work", "a", "b")).FullName;

        var config = AppGraphConfig.Load(null, nested);

        var work = Path.Combine(_root, "work");
        Assert.Equal(
            (file, Path.Combine(work, "api", "Shop.sln"), Path.Combine(_root, "ui"), Path.Combine(work, "out"), "development", "APPGRAPH_SQL_PASSWORD"),
            (config.SourceFile, config.SolutionPath, config.FrontendPath, config.OutputPath, config.FrontendConfiguration, config.PasswordVariable));
    }

    [Fact]
    public void A_misspelled_setting_or_bad_json_is_an_error()
    {
        var misspelled = Write("a/appgraph.json", """{ "solutoin": "x.sln" }""");
        var e = Assert.Throws<ConfigException>(() => AppGraphConfig.Load(misspelled, _root));
        Assert.Contains("solutoin", e.Message);

        var broken = Write("b/appgraph.json", "{ \"solution\": ");
        Assert.StartsWith($"{broken} (line 1) is not a valid AppGraph config", Assert.Throws<ConfigException>(() => AppGraphConfig.Load(broken, _root)).Message);

        Assert.Equal($"Config file '{Path.Combine(_root, "none.json")}' does not exist.",
            Assert.Throws<ConfigException>(() => AppGraphConfig.Load("none.json", _root)).Message);
    }

    [Fact]
    public void Command_line_options_override_the_file()
    {
        var (options, rest) = GlobalOptions.Parse(["query", "--configuration", "production", "screens", "--no-db", "--depth", "2", "-v"]);
        Assert.Equal(["query", "screens", "--depth", "2"], rest);
        Assert.Equal(new GlobalOptions(FrontendConfiguration: "production", NoDatabase: true, Verbose: true), options);

        var config = new AppGraphConfig("x.sln", "ui", Database: "Server=db").With(options);
        Assert.Equal(("x.sln", "ui", "production", (string?)null), (config.Solution, config.Frontend, config.FrontendConfiguration, config.Database));

        var off = new AppGraphConfig("x.sln", "ui").With(GlobalOptions.Parse(["--no-frontend"]).Options);
        Assert.Null(off.FrontendPath);

        Assert.Equal("--solution needs a value.", Assert.Throws<ConfigException>(() => GlobalOptions.Parse(["--solution", "--verbose"])).Message);
    }

    [Fact]
    public void Problems_for_scan_say_how_to_fix_them()
    {
        Assert.Equal(["No solution is configured. Run './appgraph init --solution <path to .sln>' or pass --solution <path>."],
            new AppGraphConfig { BaseDirectory = _root }.ProblemsForScan());

        Write("api/Shop.sln", "");
        Directory.CreateDirectory(Path.Combine(_root, "ui"));
        Assert.Equal([$"The frontend '{Path.Combine(_root, "ui")}' has no angular.json. Point \"frontend\" at the Angular workspace folder, or pass --no-frontend."],
            new AppGraphConfig("api/Shop.sln", "ui") { BaseDirectory = _root }.ProblemsForScan());
    }

    [Fact]
    public void The_password_comes_from_the_environment()
    {
        var variable = "APPGRAPH_TEST_PW_" + Guid.NewGuid().ToString("N");
        var config = new AppGraphConfig(Database: "Server=db;Database=Shop;User Id=reader", PasswordVariable: variable);

        Assert.Equal(((string?)null, $"{variable} is not set, so the database cannot be read"), Scan.ConnectionString(config));

        Environment.SetEnvironmentVariable(variable, "s3cret");
        try
        {
            var (connection, problem) = Scan.ConnectionString(config);
            Assert.Null(problem);
            Assert.Equal("Data Source=db;Initial Catalog=Shop;User ID=reader;Password=s3cret", connection);
            Assert.Equal("Data Source=db;Initial Catalog=Shop;User ID=reader;Password=*****", Scan.Masked(connection!));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        // A password written in the connection string still works, with a warning; integrated security needs none.
        Assert.Equal("the connection string contains a password; keep it out of files by using an environment variable",
            Scan.ConnectionString(config with { Database = "Server=db;User Id=sa;Password=x" }).Problem);
        Assert.Equal(("Data Source=db;Integrated Security=True", (string?)null),
            Scan.ConnectionString(config with { Database = "Server=db;Integrated Security=true" }));
        Assert.Equal(((string?)null, "no database is configured"), Scan.ConnectionString(config with { Database = null }));
    }
}
