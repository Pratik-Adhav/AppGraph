using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppGraph.Reports;

public enum ReportKind
{
    Summary,
    Dependencies,
    Api,
    Database,
    Impact,
    Frontend,
}

/// <summary>A rendered report: the same model as Markdown and as JSON.</summary>
public sealed record RenderedReport(ReportKind Kind, string FileName, string Markdown, string Json);

public static class ReportWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep '<', '>' and '|' readable; the output is not HTML
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(object report) => JsonSerializer.Serialize(report, report.GetType(), JsonOptions).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";

    public static RenderedReport Render(SolutionSummaryReport r) => new(ReportKind.Summary, "summary", MarkdownRenderer.Render(r), ToJson(r));

    public static RenderedReport Render(DependencyReport r) => new(ReportKind.Dependencies, "dependencies", MarkdownRenderer.Render(r), ToJson(r));

    public static RenderedReport Render(ApiReport r) => new(ReportKind.Api, "api", MarkdownRenderer.Render(r), ToJson(r));

    public static RenderedReport Render(DatabaseReport r) => new(ReportKind.Database, "database", MarkdownRenderer.Render(r), ToJson(r));

    public static RenderedReport Render(FrontendReport r) => new(ReportKind.Frontend, "frontend", MarkdownRenderer.Render(r), ToJson(r));

    /// <param name="fileName">Defaults to <c>impact-&lt;sanitized target label&gt;</c>.</param>
    public static RenderedReport Render(ImpactReport r, string? fileName = null)
        => new(ReportKind.Impact, fileName ?? "impact-" + Sanitize(r.Target.Label), MarkdownRenderer.Render(r), ToJson(r));

    /// <summary>The five target-independent reports.</summary>
    public static IReadOnlyList<RenderedReport> RenderStandard(ReportGenerator generator)
        => [Render(generator.Summary()), Render(generator.Dependencies()), Render(generator.Api()), Render(generator.Database()), Render(generator.Frontend())];

    /// <summary>Writes <c>&lt;name&gt;.md</c> and <c>&lt;name&gt;.json</c>; returns the paths written.</summary>
    public static IReadOnlyList<string> Write(string directory, RenderedReport report)
    {
        Directory.CreateDirectory(directory);
        var md = Path.Combine(directory, report.FileName + ".md");
        var json = Path.Combine(directory, report.FileName + ".json");
        File.WriteAllText(md, report.Markdown);
        File.WriteAllText(json, report.Json);
        return [md, json];
    }

    private static string Sanitize(string label)
    {
        var chars = label.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray();
        return new string(chars).Trim('_');
    }
}
