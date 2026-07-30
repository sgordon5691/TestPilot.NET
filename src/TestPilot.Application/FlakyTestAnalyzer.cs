using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.Application;

/// <summary>
/// Flags test cases whose outcome is inconsistent across recent runs (both passed and
/// failed at least once) - a strong signal of flakiness regardless of run order.
/// </summary>
public sealed class FlakyTestAnalyzer : IAnalyzer
{
    public string Id => "FLAKY001";

    public Task<IEnumerable<Diagnostic>> AnalyzeAsync(
        TestSuite suite,
        IReadOnlyList<TestRun> history,
        CancellationToken cancellationToken)
    {
        var diagnostics = new List<Diagnostic>();

        var resultsByTestCase = history
            .SelectMany(run => run.Results)
            .GroupBy(r => r.TestCaseId);

        foreach (var group in resultsByTestCase)
        {
            var passed = group.Count(r => r.Outcome == TestOutcome.Passed);
            var failed = group.Count(r => r.Outcome == TestOutcome.Failed);

            if (passed == 0 || failed == 0)
            {
                continue;
            }

            var total = passed + failed;
            var flakinessScore = (double)Math.Min(passed, failed) / total;

            diagnostics.Add(new Diagnostic
            {
                RuleId = Id,
                Severity = DiagnosticSeverity.Warning,
                Message = $"Test result is inconsistent across recent runs: {passed} passed, {failed} failed "
                    + $"out of {total} (flakiness score {flakinessScore:P0}).",
                TestCaseId = group.Key,
            });
        }

        return Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
    }
}
