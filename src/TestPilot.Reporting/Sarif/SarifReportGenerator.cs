using System.Text.Json;
using System.Text.Json.Serialization;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Reporting.Sarif;

/// <summary>
/// Emits SARIF 2.1.0 (https://sarifweb.azurewebsites.net/), the format GitHub Code Scanning
/// (and most other CI security/quality dashboards) expect, so TestPilot's diagnostics can show
/// up as inline PR annotations instead of only in a standalone report.
/// </summary>
public sealed class SarifReportGenerator : IReportGenerator
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Descriptions for TestPilot's own known rules; an unrecognized RuleId (e.g. from a future
    // or third-party IAnalyzer) still reports fine, just without a shortDescription.
    private static readonly IReadOnlyDictionary<string, string> KnownRuleDescriptions = new Dictionary<string, string>
    {
        ["FLAKY001"] = "A test with both passing and failing outcomes across recorded history.",
        ["SLOW001"] = "A test averaging more than 3x the suite's own average duration.",
        ["TP0001"] = "A test method has an empty body and does not verify anything.",
        ["TP0002"] = "Avoid calling Thread.Sleep in test code.",
        ["BUNIT0001"] = "A local bUnit context was created without a using statement.",
        ["PW0001"] = "A hard-coded delay was used instead of Playwright's auto-waiting.",
    };

    public string Format => "sarif";

    public Task GenerateAsync(AnalysisResult result, Stream output, CancellationToken cancellationToken)
    {
        var ruleIds = result.Diagnostics
            .Select(d => d.RuleId)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        var sarifLog = new SarifLog
        {
            Runs =
            [
                new SarifRun
                {
                    Tool = new SarifTool
                    {
                        Driver = new SarifDriver
                        {
                            Rules = ruleIds.Select(ToSarifRule).ToList(),
                        },
                    },
                    Results = result.Diagnostics.Select(ToSarifResult).ToList(),
                },
            ],
        };

        return JsonSerializer.SerializeAsync(output, sarifLog, Options, cancellationToken);
    }

    private static SarifRule ToSarifRule(string ruleId) => new()
    {
        Id = ruleId,
        ShortDescription = KnownRuleDescriptions.TryGetValue(ruleId, out var description)
            ? new SarifMessage { Text = description }
            : null,
    };

    private static SarifResult ToSarifResult(Diagnostic diagnostic) => new()
    {
        RuleId = diagnostic.RuleId,
        Level = ToSarifLevel(diagnostic.Severity),
        Message = new SarifMessage { Text = diagnostic.Message },
        Locations = diagnostic.Location is { } location
            ? [ToSarifLocation(location)]
            : null,
    };

    private static SarifLocation ToSarifLocation(SourceLocation location) => new()
    {
        PhysicalLocation = new SarifPhysicalLocation
        {
            ArtifactLocation = new SarifArtifactLocation { Uri = location.FilePath.Replace('\\', '/') },
            Region = new SarifRegion { StartLine = location.Line },
        },
    };

    private static string ToSarifLevel(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Error => "error",
        DiagnosticSeverity.Warning => "warning",
        _ => "note",
    };
}
