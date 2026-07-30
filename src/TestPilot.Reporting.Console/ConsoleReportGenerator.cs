using System.Globalization;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Reporting.Console;

public sealed class ConsoleReportGenerator : IReportGenerator
{
    public string Format => "console";

    public async Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken)
    {
        await using var writer = new StreamWriter(output, leaveOpen: true) { NewLine = "\n" };

        await writer.WriteLineAsync("TestPilot.NET Analysis Report");
        await writer.WriteLineAsync($"Suite: {result.SuiteId}");
        await writer.WriteLineAsync();

        await WriteMetricsAsync(writer, result.Metrics);
        await writer.WriteLineAsync();
        await WriteDiagnosticsAsync(writer, result.Diagnostics);

        await writer.FlushAsync(cancellationToken);
    }

    private static async Task WriteMetricsAsync(TextWriter writer, TestHealthMetrics? metrics)
    {
        if (metrics is null)
        {
            await writer.WriteLineAsync("Health Metrics: (not available)");
            return;
        }

        await writer.WriteLineAsync("Health Metrics:");
        await writer.WriteLineAsync($"  Flakiness Score:   {metrics.FlakinessScore.ToString("P1", CultureInfo.InvariantCulture)}");
        await writer.WriteLineAsync($"  Average Duration:  {metrics.AverageDuration}");
        await writer.WriteLineAsync($"  Runs Analyzed:     {metrics.TotalRunsAnalyzed}");
    }

    private static async Task WriteDiagnosticsAsync(TextWriter writer, IReadOnlyList<Diagnostic> diagnostics)
    {
        if (diagnostics.Count == 0)
        {
            await writer.WriteLineAsync("Diagnostics: none");
            return;
        }

        await writer.WriteLineAsync($"Diagnostics ({diagnostics.Count}):");

        foreach (var diagnostic in diagnostics)
        {
            var testCaseSuffix = diagnostic.TestCaseId is null
                ? string.Empty
                : $" (TestCase: {diagnostic.TestCaseId})";

            await writer.WriteLineAsync(
                $"  [{diagnostic.Severity.ToString().ToUpperInvariant()}] {diagnostic.RuleId}: {diagnostic.Message}{testCaseSuffix}");
        }
    }
}
