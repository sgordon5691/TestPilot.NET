using System.Text;
using TestPilot.Domain;

namespace TestPilot.MSTest.Tests;

/// <summary>
/// TrxResultReader itself is thoroughly tested in TestPilot.Trx.Tests; this just confirms the
/// adapter actually wires FrameworkName and ParseResultsAsync through to it.
/// </summary>
public class MSTestTestFrameworkAdapterTests
{
    private const string MinimalTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Times start="2026-07-30T15:59:20.259Z" finish="2026-07-30T15:59:21.994Z" />
          <Results>
            <UnitTestResult testId="00e92a85-5027-ad83-d3b3-0b7be6c15f1e" duration="00:00:00.001" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest id="00e92a85-5027-ad83-d3b3-0b7be6c15f1e">
              <TestMethod codeBase="D:\build\MyTests.dll" className="MyProject.Tests.CalculatorTests" name="Add_ReturnsSum" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    [Test]
    public void FrameworkName_IsMstest()
    {
        var adapter = new MSTestTestFrameworkAdapter();

        Assert.That(adapter.FrameworkName, Is.EqualTo("mstest"));
    }

    [Test]
    public async Task ParseResultsAsync_DelegatesToTrxResultReader()
    {
        var adapter = new MSTestTestFrameworkAdapter();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(MinimalTrx));

        var run = await adapter.ParseResultsAsync(stream, CancellationToken.None);

        Assert.That(run.SuiteId, Is.EqualTo("MyTests.dll"));
        Assert.That(run.Results, Has.Count.EqualTo(1));
        Assert.That(run.Results[0].TestCaseId, Is.EqualTo("MyProject.Tests.CalculatorTests.Add_ReturnsSum"));
        Assert.That(run.Results[0].Outcome, Is.EqualTo(TestOutcome.Passed));
    }
}
