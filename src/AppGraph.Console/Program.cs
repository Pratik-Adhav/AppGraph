namespace AppGraph.ConsoleHost;

internal static class Program
{
    private const string Help = """
        AppGraph: one knowledge graph of an Angular frontend, a .NET solution and a SQL Server database.

        First time
          ./appgraph init --solution <app.sln> [--frontend <angular folder>] [--db "<connection string without password>"]
          export APPGRAPH_SQL_PASSWORD='<password>'      (only when a database is configured)
          ./appgraph doctor                              checks .NET, the solution, the database, Node and the frontend

        Every time
          ./appgraph scan                                scans into out/<App>_<yyyyMMddHHmmss>/ and says what to open

        Explore the latest scan (add --run <folder name> for an older one)
          ./appgraph query screens | api-calls | unused-endpoints | endpoints | tables | paths <name> | ...
          ./appgraph query                               lists every query
          ./appgraph report impact <name>                what a change to <name> affects, frontend to database
          ./appgraph report [summary|api|database|frontend|dependencies|context]

        Options (override appgraph.json for one run)
          --solution <path>  --frontend <path>  --configuration <angular build configuration>  --db "<connection string>"
          --password-variable <name>  --output <folder>  --no-db  --no-frontend  --config <file>  --verbose (full tables)

        Settings live in appgraph.json (in the current folder, a parent folder, or the AppGraph folder).
        """;

    private static async Task<int> Main(string[] args)
    {
        GlobalOptions options;
        string[] rest;
        AppGraphConfig config;
        try
        {
            (options, rest) = GlobalOptions.Parse(args);
            config = AppGraphConfig.Load(options.ConfigFile, Directory.GetCurrentDirectory()).With(options);
        }
        catch (ConfigException e)
        {
            Console.Error.WriteLine($"✗ {e.Message}");
            return 2;
        }

        var command = rest.Length == 0 ? "scan" : rest[0];
        switch (command)
        {
            case "help" or "--help" or "-h":
                Console.WriteLine(Help);
                return 0;
            case "scan":
                if (rest.Length > 1)
                    return Unknown(string.Join(' ', rest[1..]));
                return await Scan.RunAsync(config, options.Verbose);
            case "doctor":
                return await Doctor.RunAsync(config, options.ConfigFile is null ? "./appgraph scan" : $"./appgraph --config {options.ConfigFile} scan");
            case "init":
                return Init(options);
            case "query" or "report":
                return Explore(command, rest[1..], config);
            default:
                return Unknown(command);
        }
    }

    private static int Unknown(string what)
    {
        Console.Error.WriteLine($"✗ Unknown command or option '{what}'. Run ./appgraph help");
        return 2;
    }

    /// <summary>Writes appgraph.json (in the current folder, or --config) from the options, keeping settings already in it.</summary>
    private static int Init(GlobalOptions options)
    {
        var path = Path.GetFullPath(options.ConfigFile ?? AppGraphConfig.FileName);
        // Start from that file when it exists (not from a parent folder's file), then apply the options.
        var config = (File.Exists(path) ? AppGraphConfig.Load(path, Directory.GetCurrentDirectory()) : new AppGraphConfig()).With(options);
        if (config.Solution is null)
        {
            Console.Error.WriteLine("✗ init needs --solution <path to .sln>. Example:");
            Console.Error.WriteLine("  ./appgraph init --solution ../MyApp/MyApp.sln --frontend ../my-app-ui --db \"Server=localhost,1433;Database=MyDb;User Id=sa;TrustServerCertificate=True\"");
            return 2;
        }
        if (config.Database is not null && !string.IsNullOrEmpty(new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(config.Database).Password))
        {
            Console.Error.WriteLine($"✗ Leave the password out of --db; AppGraph reads it from {config.PasswordVariable} so it is never stored in a file.");
            return 2;
        }
        File.WriteAllText(path, config.ToJson());
        Console.WriteLine($"Wrote {path}");
        Console.Write(config.ToJson());
        Console.WriteLine();
        if (config.Database is not null)
            Console.WriteLine($"Next: export {config.PasswordVariable}='<password>', then ./appgraph doctor");
        else
            Console.WriteLine("Next: ./appgraph doctor");
        return 0;
    }

    /// <summary>appgraph query|report ...: the latest run folder (out/latest-run.txt), or --run &lt;folder name&gt;.</summary>
    private static int Explore(string command, string[] args, AppGraphConfig config)
    {
        var rest = args.ToList();
        string? runName = null;
        var at = rest.IndexOf("--run");
        if (at >= 0)
        {
            if (at + 1 >= rest.Count)
            {
                Console.Error.WriteLine("✗ --run needs a run folder name, e.g. --run OnlineCourse_20261109153000");
                return 2;
            }
            runName = rest[at + 1];
            rest.RemoveRange(at, 2);
        }

        var run = RunFolders.Resolve(config.OutputPath, runName);
        if (run is null)
        {
            Console.Error.WriteLine(runName is null
                ? $"✗ No completed scan in {config.OutputPath}; run ./appgraph scan first."
                : $"✗ Run folder '{runName}' not found in {config.OutputPath}.");
            return 2;
        }
        Console.WriteLine($"Using run {Path.GetFileName(run)}");
        var db = Path.Combine(run, "appgraph.db");
        return command == "query"
            ? QueryCommands.Run(rest.ToArray(), db)
            : ReportCommands.Run(rest.ToArray(), db, Path.Combine(run, "reports"));
    }
}
