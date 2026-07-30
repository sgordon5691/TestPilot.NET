using TestPilot.Application;
using TestPilot.Domain;

namespace TestPilot.Application.Tests;

public class SlowTestAnalyzerTests
{
    private static readonly TestSuite EmptySuite = new()
    {
        Id = "MyTests.dll",
        Name = "MyTests.dll",
        TestCases = [],
    };

    private static TestRun CreateRun(params (string TestCaseId, double DurationMs)[] results)
        => new()
        {
            Id = Guid.NewGuid().ToString(),
            SuiteId = "MyTests.dll",
            Timestamp = DateTimeOffset.UtcNow,
            Duration = TimeSpan.FromSeconds(1),
            Results = results
                .Select(r => new TestCaseResult
                {
                    TestCaseId = r.TestCaseId,
                    Outcome = TestOutcome.Passed,
                    Duration = TimeSpan.FromMilliseconds(r.DurationMs),
                })
                .ToList(),
        };

    private static readonly SlowTestAnalyzer Analyzer = new();

    [Test]
    public async Task AnalyzeAsync_WithNoHistory_ReturnsNoDiagnostics()
    {
        var diagnostics = await Analyzer.AnalyzeAsync(EmptySuite, [], CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_WhenAllTestsAreSimilarlyFast_ReturnsNoDiagnostics()
    {
        var history = new[]
        {
            CreateRun(("A", 10), ("B", 12), ("C", 9)),
        };

        var diagnostics = await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_FlagsOnlyTheOutlierTestCase()
    {
        // The threshold is relative to the average of all test-case averages, so a lone
        // outlier needs enough fast peers pulling that average down to actually cross 3x.
        var history = new[]
        {
            CreateRun(("Fast1", 10), ("Fast2", 10), ("Fast3", 10), ("Fast4", 10), ("Fast5", 10), ("Fast6", 10), ("Slow", 1000)),
        };

        var diagnostics = (await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None)).ToList();

        Assert.That(diagnostics, Has.Count.EqualTo(1));
        Assert.That(diagnostics[0].TestCaseId, Is.EqualTo("Slow"));
        Assert.That(diagnostics[0].RuleId, Is.EqualTo("SLOW001"));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Info));
    }

    [Test]
    public async Task AnalyzeAsync_AveragesDurationAcrossMultipleRuns()
    {
        var history = new[]
        {
            CreateRun(("A", 10), ("B", 10), ("C", 10), ("D", 10), ("E", 10), ("F", 10), ("Slow", 900)),
            CreateRun(("A", 10), ("B", 10), ("C", 10), ("D", 10), ("E", 10), ("F", 10), ("Slow", 1100)),
        };

        var diagnostics = (await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None)).ToList();

        Assert.That(diagnostics, Has.Count.EqualTo(1));
        Assert.That(diagnostics[0].TestCaseId, Is.EqualTo("Slow"));
        Assert.That(diagnostics[0].Message, Does.Contain("1000ms"));
    }
}
