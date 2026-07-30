using System.Text;
using TestPilot.Domain;
using TestPilot.NUnit;

namespace TestPilot.NUnit.Tests;

public class NUnitResultParsingTests
{
    private const string SampleXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <test-run id="2" name="MyTests.dll" testcasecount="3" result="Failed" total="3" passed="1" failed="1" inconclusive="0" skipped="1" start-time="2026-07-30 10:00:00Z" end-time="2026-07-30 10:00:02Z" duration="2.500000">
          <test-suite type="Assembly" id="0-1000" name="MyTests.dll" fullname="/build/MyTests.dll">
            <test-suite type="TestSuite" name="MyNamespace" fullname="MyNamespace">
              <test-suite type="TestFixture" name="MyTests" fullname="MyNamespace.MyTests">
                <test-case id="0-1001" name="Passes" fullname="MyNamespace.MyTests.Passes" result="Passed" duration="0.001000" />
                <test-case id="0-1002" name="Fails" fullname="MyNamespace.MyTests.Fails" result="Failed" duration="0.002000">
                  <failure>
                    <message><![CDATA[Expected: 1 But was: 2]]></message>
                    <stack-trace><![CDATA[at MyNamespace.MyTests.Fails() in Tests.cs:line 10]]></stack-trace>
                  </failure>
                </test-case>
                <test-case id="0-1003" name="Skipped" fullname="MyNamespace.MyTests.Skipped" result="Skipped" duration="0.000000" />
              </test-suite>
            </test-suite>
          </test-suite>
        </test-run>
        """;

    private static Task<TestRun> ParseAsync(string xml)
    {
        var adapter = new NUnitTestFrameworkAdapter();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return adapter.ParseResultsAsync(stream, CancellationToken.None);
    }

    [Test]
    public async Task ParseResultsAsync_ExtractsSuiteIdFromAssemblySuite()
    {
        var run = await ParseAsync(SampleXml);

        Assert.That(run.SuiteId, Is.EqualTo("MyTests.dll"));
    }

    [Test]
    public async Task ParseResultsAsync_ParsesRunLevelTimestampAndDuration()
    {
        var run = await ParseAsync(SampleXml);

        Assert.That(run.Timestamp, Is.EqualTo(new DateTimeOffset(2026, 7, 30, 10, 0, 0, TimeSpan.Zero)));
        Assert.That(run.Duration, Is.EqualTo(TimeSpan.FromSeconds(2.5)));
    }

    [Test]
    public async Task ParseResultsAsync_FlattensNestedTestSuitesIntoAllResults()
    {
        var run = await ParseAsync(SampleXml);

        Assert.That(run.Results, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task ParseResultsAsync_MapsOutcomesCorrectly()
    {
        var run = await ParseAsync(SampleXml);

        Assert.That(run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Passes").Outcome, Is.EqualTo(TestOutcome.Passed));
        Assert.That(run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Fails").Outcome, Is.EqualTo(TestOutcome.Failed));
        Assert.That(run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Skipped").Outcome, Is.EqualTo(TestOutcome.Skipped));
    }

    [Test]
    public async Task ParseResultsAsync_CapturesFailureMessageAndStackTrace()
    {
        var run = await ParseAsync(SampleXml);

        var failed = run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Fails");

        Assert.That(failed.Failure, Is.Not.Null);
        Assert.That(failed.Failure!.Message, Is.EqualTo("Expected: 1 But was: 2"));
        Assert.That(failed.Failure.StackTrace, Does.Contain("MyNamespace.MyTests.Fails"));
    }

    [Test]
    public async Task ParseResultsAsync_PassingTestHasNoFailure()
    {
        var run = await ParseAsync(SampleXml);

        var passed = run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Passes");

        Assert.That(passed.Failure, Is.Null);
    }

    [Test]
    public async Task ParseResultsAsync_ParsesPerTestCaseDuration()
    {
        var run = await ParseAsync(SampleXml);

        var fails = run.Results.Single(r => r.TestCaseId == "MyNamespace.MyTests.Fails");

        Assert.That(fails.Duration, Is.EqualTo(TimeSpan.FromSeconds(0.002)));
    }
}
