using Microsoft.CodeAnalysis;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.NUnit;

public sealed class NUnitTestFrameworkAdapter : ITestFrameworkAdapter
{
    public string FrameworkName => "NUnit";

    public IReadOnlyList<TestCase> DiscoverTests(Compilation compilation)
        => NUnitTestDiscoverer.Discover(compilation);

    public Task<TestRun> ParseResultsAsync(Stream resultFile, CancellationToken cancellationToken)
        => NUnitResultXmlReader.ReadAsync(resultFile, cancellationToken);
}
