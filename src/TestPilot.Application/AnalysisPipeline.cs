using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Application;

/// <summary>
/// Runs the configured <see cref="IAnalyzer"/> set against a suite and its run history,
/// fanning them out concurrently since each analyzer is a pure function over the same
/// input snapshot, then aggregates diagnostics and suite-level health metrics.
/// </summary>
public sealed class AnalysisPipeline
{
    private readonly IReadOnlyList<IAnalyzer> _analyzers;

    public AnalysisPipeline(IEnumerable<IAnalyzer> analyzers)
    {
        _analyzers = analyzers.ToList();
    }

    public async Task<AnalysisResult> AnalyzeAsync(
        TestSuite suite,
        IReadOnlyList<TestRun> history,
        CancellationToken cancellationToken)
    {
        var analyzerResults = await Task.WhenAll(
            _analyzers.Select(analyzer => analyzer.AnalyzeAsync(suite, history, cancellationToken)));

        return new AnalysisResult
        {
            SuiteId = suite.Id,
            Diagnostics = analyzerResults.SelectMany(diagnostics => diagnostics).ToList(),
            Metrics = ComputeMetrics(suite, history),
        };
    }

    private static TestHealthMetrics ComputeMetrics(TestSuite suite, IReadOnlyList<TestRun> history)
    {
        if (history.Count == 0)
        {
            return new TestHealthMetrics
            {
                SuiteId = suite.Id,
                FlakinessScore = 0,
                AverageDuration = TimeSpan.Zero,
                TotalRunsAnalyzed = 0,
            };
        }

        var resultsByTestCase = history.SelectMany(run => run.Results).GroupBy(r => r.TestCaseId).ToList();

        var flakyTestCaseCount = resultsByTestCase.Count(group =>
            group.Any(r => r.Outcome == TestOutcome.Passed) && group.Any(r => r.Outcome == TestOutcome.Failed));

        var flakinessScore = resultsByTestCase.Count == 0
            ? 0
            : (double)flakyTestCaseCount / resultsByTestCase.Count;

        var averageDurationTicks = history.Average(run => run.Duration.Ticks);

        return new TestHealthMetrics
        {
            SuiteId = suite.Id,
            FlakinessScore = flakinessScore,
            AverageDuration = TimeSpan.FromTicks((long)averageDurationTicks),
            TotalRunsAnalyzed = history.Count,
        };
    }
}
