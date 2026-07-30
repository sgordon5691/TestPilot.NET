using System.Text;
using TestPilot.Reporting.Console;

namespace TestPilot.Reporting.Tests;

public class ConsoleReportGeneratorTests
{
    [Test]
    public async Task GenerateAsync_ProducesExpectedOutput()
    {
        var generator = new ConsoleReportGenerator();
        using var stream = new MemoryStream();

        await generator.GenerateAsync(AnalysisResultFixture.Create(), stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()));
    }
}
