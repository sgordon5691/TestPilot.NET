using System.Text;
using TestPilot.Reporting.Markdown;

namespace TestPilot.Reporting.Tests;

public class MarkdownReportGeneratorTests
{
    [Test]
    public async Task GenerateAsync_ProducesExpectedOutput()
    {
        var generator = new MarkdownReportGenerator();
        using var stream = new MemoryStream();

        await generator.GenerateAsync(AnalysisResultFixture.Create(), stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()), "md");
    }
}
