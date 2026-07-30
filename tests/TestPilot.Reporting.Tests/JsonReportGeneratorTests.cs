using System.Text;
using TestPilot.Reporting.Json;

namespace TestPilot.Reporting.Tests;

public class JsonReportGeneratorTests
{
    [Test]
    public async Task GenerateAsync_ProducesExpectedOutput()
    {
        var generator = new JsonReportGenerator();
        using var stream = new MemoryStream();

        await generator.GenerateAsync(AnalysisResultFixture.Create(), stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()), "json");
    }
}
