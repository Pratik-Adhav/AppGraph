using System.Diagnostics;
using AppGraph.Discovery;
using AppGraph.FrontendAnalysis;

namespace AppGraph.ConsoleHost;

/// <summary>
/// <c>appgraph doctor</c>: checks everything a scan needs and says how to fix what is missing. ✓ ok, ! a part will be skipped,
/// ✗ the scan cannot run. Exit code 1 when anything is ✗.
/// </summary>
internal static class Doctor
{
    public static async Task<int> RunAsync(AppGraphConfig config, string scanCommand = "./appgraph scan")
    {
        var failed = false;
        void Ok(string what) => Console.WriteLine($"  ✓ {what}");
        void Warn(string what, string fix) => Console.WriteLine($"  ! {what}\n      fix: {fix}");
        void Fail(string what, string fix)
        {
            failed = true;
            Console.WriteLine($"  ✗ {what}\n      fix: {fix}");
        }

        Console.WriteLine("AppGraph doctor");
        Console.WriteLine(config.SourceFile is null ? "  config: none found (using command-line options and defaults)" : $"  config: {config.SourceFile}");
        Console.WriteLine();

        // .NET
        try
        {
            MsBuildRegistration.EnsureRegistered();
            Ok($".NET SDK / MSBuild {MsBuildRegistration.RegisteredInstance}");
        }
        catch (Exception e)
        {
            Fail($".NET SDK not usable: {e.Message}", "install the .NET 10 SDK (dotnet --list-sdks)");
        }

        // Solution
        if (config.SolutionPath is null)
            Fail("no solution configured", "./appgraph init --solution <path to .sln>");
        else if (!File.Exists(config.SolutionPath))
            Fail($"solution not found: {config.SolutionPath}", $"fix \"solution\" in {config.SourceFile ?? AppGraphConfig.FileName}");
        else
        {
            Ok($"solution {config.SolutionPath}");
            var dir = Path.GetDirectoryName(config.SolutionPath)!;
            var unrestored = Directory.EnumerateFiles(dir, "*.csproj", SearchOption.AllDirectories)
                .Where(p => !p.Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj" or "node_modules"))
                .Where(p => !File.Exists(Path.Combine(Path.GetDirectoryName(p)!, "obj", "project.assets.json")))
                .Select(p => Path.GetRelativePath(dir, p)).ToList();
            if (unrestored.Count > 0)
                Warn($"{unrestored.Count} project(s) not restored ({string.Join(", ", unrestored.Take(3))}{(unrestored.Count > 3 ? ", ..." : "")})", $"dotnet restore \"{config.SolutionPath}\"");
        }

        // Database
        if (config.Database is null)
            Warn("no database configured: database analysis will be skipped", "add \"database\": \"Server=...;Database=...;User Id=...;TrustServerCertificate=True\" to appgraph.json");
        else
        {
            var (connection, problem) = Scan.ConnectionString(config);
            if (connection is null)
                Warn(problem!, $"export {config.PasswordVariable}='<password>'   (in your shell, or add it to ~/.zshrc)");
            else
            {
                try
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection) { ConnectTimeout = 8 };
                    await using var sql = new Microsoft.Data.SqlClient.SqlConnection(builder.ConnectionString);
                    await sql.OpenAsync(timeout.Token);
                    Ok($"database {sql.Database} on {sql.DataSource} (SQL Server {sql.ServerVersion})");
                    if (problem is not null)
                        Warn(problem, $"remove the password from the connection string and export {config.PasswordVariable}='<password>'");
                }
                catch (Exception e)
                {
                    Fail($"cannot connect to the database: {e.Message.Split('\n')[0]}", "start SQL Server (e.g. docker start <container>) and check \"database\" and the password");
                }
            }
        }

        // Frontend
        if (config.FrontendPath is null)
            Warn("no frontend configured: frontend analysis will be skipped", "add \"frontend\": \"<path to the Angular workspace>\" to appgraph.json");
        else if (!File.Exists(Path.Combine(config.FrontendPath, "angular.json")))
            Fail($"no angular.json in {config.FrontendPath}", "point \"frontend\" at the folder that contains angular.json");
        else
        {
            Ok($"frontend {config.FrontendPath} (links use the '{config.FrontendConfiguration}' build configuration)");
            if (!Directory.Exists(Path.Combine(config.FrontendPath, "node_modules")))
                Warn("the frontend has no node_modules: Angular types cannot be resolved", $"cd \"{config.FrontendPath}\" && npm install");

            var node = await NodeVersionAsync();
            if (node is null)
                Fail("Node.js not found", "install Node.js 18 or newer (https://nodejs.org) and make sure 'node' is on PATH");
            else if (FrontendAnalyzer.ParseNodeMajor(node) is { } major && major < FrontendAnalyzer.MinimumNodeMajor)
                Fail($"Node.js {node.Trim()} is too old", $"install Node.js {FrontendAnalyzer.MinimumNodeMajor} or newer");
            else
                Ok($"Node.js {node.Trim()}");

            var tool = FrontendAnalyzer.FindToolDirectory();
            if (tool is null)
                Fail("the frontend analyzer (tools/appgraph-ts) was not found", "run AppGraph from its repository");
            else if (!File.Exists(Path.Combine(tool, "node_modules", "typescript", "package.json")))
                Fail("the frontend analyzer's dependencies are not installed", $"npm ci --prefix \"{tool}\"");
            else
                Ok("frontend analyzer (tools/appgraph-ts) installed");
        }

        // Output
        try
        {
            Directory.CreateDirectory(config.OutputPath);
            Ok($"results go to {config.OutputPath}");
        }
        catch (Exception e)
        {
            Fail($"cannot create the output folder {config.OutputPath}: {e.Message}", "set \"output\" to a writable folder");
        }

        Console.WriteLine();
        Console.WriteLine(failed ? $"Fix the ✗ items, then run {scanCommand}" : $"Ready: run {scanCommand}");
        return failed ? 1 : 0;
    }

    private static async Task<string?> NodeVersionAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("node", "--version") { RedirectStandardOutput = true, UseShellExecute = false });
            if (process is null)
                return null;
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return process.ExitCode == 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
