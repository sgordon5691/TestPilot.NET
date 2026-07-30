using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Application;

/// <summary>
/// Flags test cases whose average duration across recent runs is more than
/// <see cref="SlowThresholdMultiplier"/>x the suite's own average test duration.
/// A relative threshold avoids false positives in suites where every test is
/// inherently slow (e.g. integration suites), unlike a fixed absolute cutoff.
/// </summary>
public sealed class SlowTestAnalyzer : IAnalyzer
{
    private const double SlowThresholdMultiplier = 3.0;

    public string Id => "SLOW001";

    public Task<IEnumerable<Diagnostic>> AnalyzeAsync(
        TestSuite suite,
        IReadOnlyList<TestRun> history,
        CancellationToken cancellationToken)
    {
        var averageDurationTicksByTestCase = history
            .SelectMany(run => run.Results)
            .GroupBy(r => r.TestCaseId)
            .ToDictionary(g => g.Key, g => g.Average(r => (double)r.Duration.Ticks));

        if (averageDurationTicksByTestCase.Count == 0)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>([]);
        }

        var suiteAverageTicks = averageDurationTicksByTestCase.Values.Average();

        if (suiteAverageTicks <= 0)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>([]);
        }

        var diagnostics = new List<Diagnostic>();
        var suiteAverage = TimeSpan.FromTicks((long)suiteAverageTicks);

        foreach (var (testCaseId, averageTicks) in averageDurationTicksByTestCase)
        {
            if (averageTicks <= suiteAverageTicks * SlowThresholdMultiplier)
            {
                continue;
            }

            var averageDuration = TimeSpan.FromTicks((long)averageTicks);

            diagnostics.Add(new Diagnostic
            {
                RuleId = Id,
                Severity = DiagnosticSeverity.Info,
                Message = $"Test averages {averageDuration.TotalMilliseconds:F0}ms, "
                    + $"{averageTicks / suiteAverageTicks:F1}x the suite average of {suiteAverage.TotalMilliseconds:F0}ms.",
                TestCaseId = testCaseId,
            });
        }

        return Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
    }
}
