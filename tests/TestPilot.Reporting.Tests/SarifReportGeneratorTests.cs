using System.Text;
using TestPilot.Domain;
using TestPilot.Reporting.Sarif;

namespace TestPilot.Reporting.Tests;

public class SarifReportGeneratorTests
{
    [Test]
    public async Task GenerateAsync_ProducesExpectedOutput()
    {
        var generator = new SarifReportGenerator();
        using var stream = new MemoryStream();

        await generator.GenerateAsync(AnalysisResultFixture.Create(), stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()), "sarif");
    }

    [Test]
    public async Task GenerateAsync_WithSourceLocation_IncludesPhysicalLocation()
    {
        var generator = new SarifReportGenerator();
        using var stream = new MemoryStream();

        var result = new AnalysisResult
        {
            SuiteId = "MyTests.dll",
            Diagnostics =
            [
                new Diagnostic
                {
                    RuleId = "TP0001",
                    Severity = DiagnosticSeverity.Warning,
                    Message = "Test method 'NotImplementedYet' has an empty body and does not verify anything",
                    Location = new SourceLocation { FilePath = @"C:\repo\MyTests\CalculatorTests.cs", Line = 42 },
                },
            ],
        };

        await generator.GenerateAsync(result, stream, CancellationToken.None);

        await Verify(Encoding.UTF8.GetString(stream.ToArray()), "sarif");
    }
}
