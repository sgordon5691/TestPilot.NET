using Microsoft.CodeAnalysis;
using TestPilot.Domain;

namespace TestPilot.Abstractions;

public interface ITestFrameworkAdapter
{
    string FrameworkName { get; }

    IReadOnlyList<TestCase> DiscoverTests(Compilation compilation);

    Task<TestRun> ParseResultsAsync(Stream resultFile, CancellationToken cancellationToken);
}
