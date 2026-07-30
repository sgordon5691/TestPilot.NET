using TestPilot.Abstractions;
using TestPilot.Application;
using TestPilot.Domain;

namespace TestPilot.Application.Tests;

public class AnalysisPipelineTests
{
    private sealed class FakeAnalyzer(string id, Func<IReadOnlyList<TestRun>, IEnumerable<Diagnostic>> analyze) : IAnalyzer
    {
        public string Id => id;

        public Task<IEnumerable<Diagnostic>> AnalyzeAsync(
            TestSuite suite, IReadOnlyList<TestRun> history, CancellationToken cancellationToken)
            => Task.FromResult(analyze(history));
    }

    private static readonly TestSuite Suite = new()
    {
        Id = "MyTests.dll",
        Name = "MyTests.dll",
        TestCases = [],
    };

    private static TestRun CreateRun(TimeSpan duration, params (string TestCaseId, TestOutcome Outcome)[] results)
        => new()
        {
            Id = Guid.NewGuid().ToString(),
            SuiteId = "MyTests.dll",
            Timestamp = DateTimeOffset.UtcNow,
            Duration = duration,
            Results = results
                .Select(r => new TestCaseResult { TestCaseId = r.TestCaseId, Outcome = r.Outcome, Duration = TimeSpan.FromMilliseconds(1) })
                .ToList(),
        };

    private static Diagnostic MakeDiagnostic(string ruleId, string testCaseId)
        => new() { RuleId = ruleId, Severity = DiagnosticSeverity.Warning, Message = "test", TestCaseId = testCaseId };

    [Test]
    public async Task AnalyzeAsync_WithNoAnalyzers_ReturnsNoDiagnostics()
    {
        var pipeline = new AnalysisPipeline([]);
        var history = new[] { CreateRun(TimeSpan.FromSeconds(1), ("Foo", TestOutcome.Passed)) };

        var result = await pipeline.AnalyzeAsync(Suite, history, CancellationToken.None);

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(result.SuiteId, Is.EqualTo("MyTests.dll"));
    }

    [Test]
    public async Task AnalyzeAsync_AggregatesDiagnosticsFromAllAnalyzers()
    {
        var analyzerA = new FakeAnalyzer("A", _ => [MakeDiagnostic("A", "Foo")]);
        var analyzerB = new FakeAnalyzer("B", _ => [MakeDiagnostic("B", "Bar")]);
        var pipeline = new AnalysisPipeline([analyzerA, analyzerB]);

        var history = new[] { CreateRun(TimeSpan.FromSeconds(1), ("Foo", TestOutcome.Passed)) };

        var result = await pipeline.AnalyzeAsync(Suite, history, CancellationToken.None);

        Assert.That(result.Diagnostics.Select(d => d.RuleId), Is.EquivalentTo(new[] { "A", "B" }));
    }

    [Test]
    public async Task AnalyzeAsync_WithEmptyHistory_ReturnsZeroedMetrics()
    {
        var pipeline = new AnalysisPipeline([]);

        var result = await pipeline.AnalyzeAsync(Suite, [], CancellationToken.None);

        Assert.That(result.Metrics, Is.Not.Null);
        Assert.That(result.Metrics!.TotalRunsAnalyzed, Is.EqualTo(0));
        Assert.That(result.Metrics.FlakinessScore, Is.EqualTo(0));
        Assert.That(result.Metrics.AverageDuration, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public async Task AnalyzeAsync_ComputesFlakinessScoreAsRatioOfFlakyTestCases()
    {
        var pipeline = new AnalysisPipeline([]);

        var history = new[]
        {
            CreateRun(TimeSpan.FromSeconds(1), ("Stable", TestOutcome.Passed), ("Flaky", TestOutcome.Passed)),
            CreateRun(TimeSpan.FromSeconds(1), ("Stable", TestOutcome.Passed), ("Flaky", TestOutcome.Failed)),
        };

        var result = await pipeline.AnalyzeAsync(Suite, history, CancellationToken.None);

        // 1 of 2 distinct test cases (Flaky) has mixed outcomes.
        Assert.That(result.Metrics!.FlakinessScore, Is.EqualTo(0.5));
    }

    [Test]
    public async Task AnalyzeAsync_ComputesAverageDurationAndRunCount()
    {
        var pipeline = new AnalysisPipeline([]);

        var history = new[]
        {
            CreateRun(TimeSpan.FromSeconds(1), ("Foo", TestOutcome.Passed)),
            CreateRun(TimeSpan.FromSeconds(3), ("Foo", TestOutcome.Passed)),
        };

        var result = await pipeline.AnalyzeAsync(Suite, history, CancellationToken.None);

        Assert.That(result.Metrics!.TotalRunsAnalyzed, Is.EqualTo(2));
        Assert.That(result.Metrics.AverageDuration, Is.EqualTo(TimeSpan.FromSeconds(2)));
    }
}
