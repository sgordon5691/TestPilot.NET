using TestPilot.Domain;

namespace TestPilot.Reporting.Tests;

internal static class AnalysisResultFixture
{
    public static AnalysisResult Create() => new()
    {
        SuiteId = "MyTests.dll",
        Metrics = new TestHealthMetrics
        {
            SuiteId = "MyTests.dll",
            FlakinessScore = 0.05,
            AverageDuration = TimeSpan.FromSeconds(1.234),
            TotalRunsAnalyzed = 10,
        },
        Diagnostics =
        [
            new Diagnostic
            {
                RuleId = "FLAKY001",
                Severity = DiagnosticSeverity.Warning,
                Message = "Test failed intermittently across recent runs.",
                TestCaseId = "MyNamespace.MyTests.Flaky",
            },
            new Diagnostic
            {
                RuleId = "SLOW002",
                Severity = DiagnosticSeverity.Info,
                Message = "Test is slower than the suite average.",
                TestCaseId = "MyNamespace.MyTests.Slow",
            },
        ],
    };
}
