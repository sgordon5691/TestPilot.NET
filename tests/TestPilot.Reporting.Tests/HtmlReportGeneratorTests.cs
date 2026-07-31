using System.Text;
using TestPilot.Reporting.Html;

namespace TestPilot.Reporting.Tests;

public class HtmlReportGeneratorTests
{
    [Test]
    public async Task GenerateAsync_ProducesExpectedOutput()
    {
        var generator = new HtmlReportGenerator();
        using var stream = new MemoryStream();

        await generator.GenerateAsync(AnalysisResultFixture.Create(), stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()), "html");
    }
}
