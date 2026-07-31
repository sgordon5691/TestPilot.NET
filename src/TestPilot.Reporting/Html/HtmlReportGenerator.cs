using System.Globalization;
using System.Net;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Reporting.Html;

public sealed class HtmlReportGenerator : IReportGenerator
{
    public string Format => "html";

    public async Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken)
    {
        await using var writer = new StreamWriter(output, leaveOpen: true) { NewLine = "\n" };

        await writer.WriteLineAsync("<!doctype html>");
        await writer.WriteLineAsync("<html lang=\"en\">");
        await writer.WriteLineAsync("<head>");
        await writer.WriteLineAsync("<meta charset=\"utf-8\">");
        await writer.WriteLineAsync($"<title>TestPilot.NET Analysis Report - {Encode(result.SuiteId)}</title>");
        await writer.WriteLineAsync(Style);
        await writer.WriteLineAsync("</head>");
        await writer.WriteLineAsync("<body>");
        await writer.WriteLineAsync("<h1>TestPilot.NET Analysis Report</h1>");
        await writer.WriteLineAsync($"<p><strong>Suite:</strong> {Encode(result.SuiteId)}</p>");

        await WriteMetricsAsync(writer, result.Metrics);
        await WriteDiagnosticsAsync(writer, result.Diagnostics);

        await writer.WriteLineAsync("</body>");
        await writer.WriteLineAsync("</html>");

        await writer.FlushAsync(cancellationToken);
    }

    private static async Task WriteMetricsAsync(TextWriter writer, TestHealthMetrics? metrics)
    {
        await writer.WriteLineAsync("<h2>Health Metrics</h2>");

        if (metrics is null)
        {
            await writer.WriteLineAsync("<p><em>Not available.</em></p>");
            return;
        }

        await writer.WriteLineAsync("<table>");
        await writer.WriteLineAsync("<tr><th>Metric</th><th>Value</th></tr>");
        await writer.WriteLineAsync($"<tr><td>Flakiness Score</td><td>{Encode(metrics.FlakinessScore.ToString("P1", CultureInfo.InvariantCulture))}</td></tr>");
        await writer.WriteLineAsync($"<tr><td>Average Duration</td><td>{Encode(metrics.AverageDuration.ToString())}</td></tr>");
        await writer.WriteLineAsync($"<tr><td>Runs Analyzed</td><td>{metrics.TotalRunsAnalyzed}</td></tr>");
        await writer.WriteLineAsync("</table>");
    }

    private static async Task WriteDiagnosticsAsync(TextWriter writer, IReadOnlyList<Diagnostic> diagnostics)
    {
        await writer.WriteLineAsync($"<h2>Diagnostics ({diagnostics.Count})</h2>");

        if (diagnostics.Count == 0)
        {
            await writer.WriteLineAsync("<p><em>None.</em></p>");
            return;
        }

        await writer.WriteLineAsync("<table>");
        await writer.WriteLineAsync("<tr><th>Severity</th><th>Rule</th><th>Test Case</th><th>Message</th></tr>");

        foreach (var diagnostic in diagnostics)
        {
            var severityClass = diagnostic.Severity.ToString().ToLowerInvariant();
            var testCaseId = diagnostic.TestCaseId ?? string.Empty;

            await writer.WriteLineAsync(
                $"<tr class=\"severity-{severityClass}\"><td>{Encode(diagnostic.Severity.ToString())}</td>"
                + $"<td>{Encode(diagnostic.RuleId)}</td><td>{Encode(testCaseId)}</td><td>{Encode(diagnostic.Message)}</td></tr>");
        }

        await writer.WriteLineAsync("</table>");
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private const string Style = """
        <style>
          :root { color-scheme: light dark; }
          body { font-family: system-ui, sans-serif; margin: 2rem; color: #1a1a1a; background: #ffffff; }
          table { border-collapse: collapse; margin-bottom: 1.5rem; }
          th, td { border: 1px solid #ccc; padding: 0.4rem 0.8rem; text-align: left; }
          th { background: #f0f0f0; }
          .severity-error { background: #fde8e8; }
          .severity-warning { background: #fff8e1; }

          @media (prefers-color-scheme: dark) {
            body { color: #e8e8e8; background: #1a1a1a; }
            th, td { border-color: #444; }
            th { background: #2a2a2a; }
            .severity-error { background: #4a2020; color: #ffd7d7; }
            .severity-warning { background: #4a3d10; color: #ffe9a8; }
          }
        </style>
        """;
}
