using Microsoft.CodeAnalysis;
using TestPilot.Abstractions;
using TestPilot.Domain;
using TestPilot.Trx;

namespace TestPilot.XUnit;

public sealed class XUnitTestFrameworkAdapter : ITestFrameworkAdapter
{
    public string FrameworkName => "xunit";

    public IReadOnlyList<TestCase> DiscoverTests(Compilation compilation)
        => XUnitTestDiscoverer.Discover(compilation);

    public Task<TestRun> ParseResultsAsync(Stream resultFile, CancellationToken cancellationToken)
        => TrxResultReader.ReadAsync(resultFile, cancellationToken);
}
