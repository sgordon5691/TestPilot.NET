using System.Globalization;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Reporting.Markdown;

public sealed class MarkdownReportGenerator : IReportGenerator
{
    public string Format => "markdown";

    public async Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken)
    {
        await using var writer = new StreamWriter(output, leaveOpen: true) { NewLine = "\n" };

        await writer.WriteLineAsync("# TestPilot.NET Analysis Report");
        await writer.WriteLineAsync();
        await writer.WriteLineAsync(FormattableString.Invariant($"**Suite:** {result.SuiteId}"));
        await writer.WriteLineAsync();

        await WriteMetricsAsync(writer, result.Metrics);
        await WriteDiagnosticsAsync(writer, result.Diagnostics);

        await writer.FlushAsync(cancellationToken);
    }

    private static async Task WriteMetricsAsync(TextWriter writer, TestHealthMetrics? metrics)
    {
        await writer.WriteLineAsync("## Health Metrics");
        await writer.WriteLineAsync();

        if (metrics is null)
        {
            await writer.WriteLineAsync("_Not available._");
            await writer.WriteLineAsync();
            return;
        }

        await writer.WriteLineAsync("| Metric | Value |");
        await writer.WriteLineAsync("| --- | --- |");
        await writer.WriteLineAsync($"| Flakiness Score | {metrics.FlakinessScore.ToString("P1", CultureInfo.InvariantCulture)} |");
        await writer.WriteLineAsync($"| Average Duration | {metrics.AverageDuration} |");
        await writer.WriteLineAsync($"| Runs Analyzed | {metrics.TotalRunsAnalyzed} |");
        await writer.WriteLineAsync();
    }

    private static async Task WriteDiagnosticsAsync(TextWriter writer, IReadOnlyList<Diagnostic> diagnostics)
    {
        await writer.WriteLineAsync($"## Diagnostics ({diagnostics.Count})");
        await writer.WriteLineAsync();

        if (diagnostics.Count == 0)
        {
            await writer.WriteLineAsync("_None._");
            return;
        }

        await writer.WriteLineAsync("| Severity | Rule | Test Case | Message |");
        await writer.WriteLineAsync("| --- | --- | --- | --- |");

        foreach (var diagnostic in diagnostics)
        {
            var testCaseId = diagnostic.TestCaseId ?? string.Empty;
            await writer.WriteLineAsync($"| {diagnostic.Severity} | {diagnostic.RuleId} | {testCaseId} | {diagnostic.Message} |");
        }
    }
}
