using TestPilot.Application;
using TestPilot.Domain;

namespace TestPilot.Application.Tests;

public class FlakyTestAnalyzerTests
{
    private static readonly TestSuite EmptySuite = new()
    {
        Id = "MyTests.dll",
        Name = "MyTests.dll",
        TestCases = [],
    };

    private static TestRun CreateRun(params (string TestCaseId, TestOutcome Outcome)[] results)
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
                    Outcome = r.Outcome,
                    Duration = TimeSpan.FromMilliseconds(10),
                })
                .ToList(),
        };

    private static readonly FlakyTestAnalyzer Analyzer = new();

    [Test]
    public async Task AnalyzeAsync_WithNoHistory_ReturnsNoDiagnostics()
    {
        var diagnostics = await Analyzer.AnalyzeAsync(EmptySuite, [], CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_TestCaseAlwaysPasses_IsNotFlagged()
    {
        var history = new[]
        {
            CreateRun(("Foo", TestOutcome.Passed)),
            CreateRun(("Foo", TestOutcome.Passed)),
            CreateRun(("Foo", TestOutcome.Passed)),
        };

        var diagnostics = await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_TestCaseAlwaysFails_IsNotFlaggedAsFlaky()
    {
        var history = new[]
        {
            CreateRun(("Foo", TestOutcome.Failed)),
            CreateRun(("Foo", TestOutcome.Failed)),
        };

        var diagnostics = await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_TestCaseWithMixedOutcomes_IsFlaggedAsFlaky()
    {
        var history = new[]
        {
            CreateRun(("Foo", TestOutcome.Passed)),
            CreateRun(("Foo", TestOutcome.Failed)),
            CreateRun(("Foo", TestOutcome.Passed)),
        };

        var diagnostics = (await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None)).ToList();

        Assert.That(diagnostics, Has.Count.EqualTo(1));
        Assert.That(diagnostics[0].RuleId, Is.EqualTo("FLAKY001"));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(diagnostics[0].TestCaseId, Is.EqualTo("Foo"));
        Assert.That(diagnostics[0].Message, Does.Contain("2 passed, 1 failed"));
    }

    [Test]
    public async Task AnalyzeAsync_OnlyFlagsTheFlakyTestCase_AmongMultiple()
    {
        var history = new[]
        {
            CreateRun(("Stable", TestOutcome.Passed), ("Flaky", TestOutcome.Passed)),
            CreateRun(("Stable", TestOutcome.Passed), ("Flaky", TestOutcome.Failed)),
        };

        var diagnostics = (await Analyzer.AnalyzeAsync(EmptySuite, history, CancellationToken.None)).ToList();

        Assert.That(diagnostics, Has.Count.EqualTo(1));
        Assert.That(diagnostics[0].TestCaseId, Is.EqualTo("Flaky"));
    }
}
