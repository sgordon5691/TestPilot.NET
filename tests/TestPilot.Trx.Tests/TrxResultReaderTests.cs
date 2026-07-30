using System.Text;
using TestPilot.Domain;
using TestPilot.Trx;

namespace TestPilot.Trx.Tests;

public class TrxResultReaderTests
{
    private const string SampleTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="4ced797b-da14-40bc-a0bf-f6dc92ac7424" name="user@machine 2026-07-30 15:59:21" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Times creation="2026-07-30T15:59:21.985Z" queuing="2026-07-30T15:59:21.985Z" start="2026-07-30T15:59:20.259Z" finish="2026-07-30T15:59:21.994Z" />
          <Results>
            <UnitTestResult testId="00e92a85-5027-ad83-d3b3-0b7be6c15f1e" testName="Passes" duration="00:00:00.0094550" outcome="Passed" />
            <UnitTestResult testId="49d6b7df-abdd-c2bd-2544-a1d8ba168e5d" testName="Fails" duration="00:00:00.0422439" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>  Assert.That(isEven, Is.True)&#xD;
          Expected: True&#xD;
          But was:  False&#xD;
        </Message>
                  <StackTrace>   at SampleApp.Tests.CalculatorTests.Fails() in UnitTest1.cs:line 35</StackTrace>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult testId="26518e9f-2848-fd5c-9b53-b9a1727bbf65" testName="Skipped" duration="00:00:00.0002130" outcome="NotExecuted" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Passes" id="00e92a85-5027-ad83-d3b3-0b7be6c15f1e">
              <TestMethod codeBase="D:\build\SampleApp.Tests.dll" className="SampleApp.Tests.CalculatorTests" name="Passes" />
            </UnitTest>
            <UnitTest name="Fails" id="49d6b7df-abdd-c2bd-2544-a1d8ba168e5d">
              <TestMethod codeBase="D:\build\SampleApp.Tests.dll" className="SampleApp.Tests.CalculatorTests" name="Fails" />
            </UnitTest>
            <UnitTest name="Skipped" id="26518e9f-2848-fd5c-9b53-b9a1727bbf65">
              <TestMethod codeBase="D:\build\SampleApp.Tests.dll" className="SampleApp.Tests.CalculatorTests" name="Skipped" />
            </UnitTest>
          </TestDefinitions>
          <ResultSummary outcome="Failed">
            <Counters total="3" executed="3" passed="1" failed="1" />
          </ResultSummary>
        </TestRun>
        """;

    private static Task<TestRun> ParseAsync(string trx)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(trx));
        return TrxResultReader.ReadAsync(stream, CancellationToken.None);
    }

    [Test]
    public async Task ReadAsync_ExtractsSuiteIdFromTestMethodCodeBase()
    {
        var run = await ParseAsync(SampleTrx);

        Assert.That(run.SuiteId, Is.EqualTo("SampleApp.Tests.dll"));
    }

    [Test]
    public async Task ReadAsync_ParsesRunLevelTimestampAndDuration()
    {
        var run = await ParseAsync(SampleTrx);

        Assert.That(run.Timestamp, Is.EqualTo(DateTimeOffset.Parse("2026-07-30T15:59:20.259Z")));
        Assert.That(run.Duration, Is.GreaterThan(TimeSpan.Zero));
    }

    [Test]
    public async Task ReadAsync_JoinsResultsWithDefinitionsIntoFullyQualifiedTestCaseIds()
    {
        var run = await ParseAsync(SampleTrx);

        Assert.That(
            run.Results.Select(r => r.TestCaseId),
            Is.EquivalentTo(new[]
            {
                "SampleApp.Tests.CalculatorTests.Passes",
                "SampleApp.Tests.CalculatorTests.Fails",
                "SampleApp.Tests.CalculatorTests.Skipped",
            }));
    }

    [Test]
    public async Task ReadAsync_MapsOutcomesCorrectly()
    {
        var run = await ParseAsync(SampleTrx);

        Assert.That(
            run.Results.Single(r => r.TestCaseId.EndsWith("Passes")).Outcome,
            Is.EqualTo(TestOutcome.Passed));
        Assert.That(
            run.Results.Single(r => r.TestCaseId.EndsWith("Fails")).Outcome,
            Is.EqualTo(TestOutcome.Failed));
        Assert.That(
            run.Results.Single(r => r.TestCaseId.EndsWith("Skipped")).Outcome,
            Is.EqualTo(TestOutcome.Skipped));
    }

    [Test]
    public async Task ReadAsync_CapturesFailureMessageAndStackTrace()
    {
        var run = await ParseAsync(SampleTrx);

        var failed = run.Results.Single(r => r.TestCaseId.EndsWith("Fails"));

        Assert.That(failed.Failure, Is.Not.Null);
        Assert.That(failed.Failure!.Message, Does.Contain("Expected: True"));
        Assert.That(failed.Failure.StackTrace, Does.Contain("CalculatorTests.Fails"));
    }

    [Test]
    public async Task ReadAsync_PassingTestHasNoFailure()
    {
        var run = await ParseAsync(SampleTrx);

        var passed = run.Results.Single(r => r.TestCaseId.EndsWith("Passes"));

        Assert.That(passed.Failure, Is.Null);
    }

    [Test]
    public async Task ReadAsync_ParsesPerTestDuration()
    {
        var run = await ParseAsync(SampleTrx);

        var fails = run.Results.Single(r => r.TestCaseId.EndsWith("Fails"));

        Assert.That(fails.Duration, Is.EqualTo(TimeSpan.Parse("00:00:00.0422439")));
    }
}
