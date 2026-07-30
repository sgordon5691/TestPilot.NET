using Microsoft.CodeAnalysis;
using TestPilot.Abstractions;
using TestPilot.Domain;
using TestPilot.Trx;

namespace TestPilot.MSTest;

public sealed class MSTestTestFrameworkAdapter : ITestFrameworkAdapter
{
    public string FrameworkName => "mstest";

    public IReadOnlyList<TestCase> DiscoverTests(Compilation compilation)
        => MSTestTestDiscoverer.Discover(compilation);

    public Task<TestRun> ParseResultsAsync(Stream resultFile, CancellationToken cancellationToken)
        => TrxResultReader.ReadAsync(resultFile, cancellationToken);
}
