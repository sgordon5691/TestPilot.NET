using TestPilot.Domain;

namespace TestPilot.Abstractions;

public interface IAnalyzer
{
    string Id { get; }

    Task<IEnumerable<Diagnostic>> AnalyzeAsync(
        TestSuite suite,
        IReadOnlyList<TestRun> history,
        CancellationToken cancellationToken);
}
