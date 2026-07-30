using TestPilot.Domain;
using TestPilot.Infrastructure;

namespace TestPilot.Infrastructure.Tests;

public class JsonLinesHistoryStoreTests
{
    private string _rootDirectory = null!;
    private JsonLinesHistoryStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _rootDirectory = Path.Combine(Path.GetTempPath(), "testpilot-history-tests", Guid.NewGuid().ToString());
        _store = new JsonLinesHistoryStore(_rootDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_rootDirectory))
        {
            Directory.Delete(_rootDirectory, recursive: true);
        }
    }

    private static TestRun CreateRun(string suiteId, string testCaseId, TestOutcome outcome)
        => new()
        {
            Id = Guid.NewGuid().ToString(),
            SuiteId = suiteId,
            Timestamp = DateTimeOffset.UtcNow,
            Duration = TimeSpan.FromSeconds(1),
            Results =
            [
                new TestCaseResult
                {
                    TestCaseId = testCaseId,
                    Outcome = outcome,
                    Duration = TimeSpan.FromMilliseconds(100),
                },
            ],
        };

    [Test]
    public async Task GetHistoryAsync_WithNoAppends_ReturnsEmpty()
    {
        var history = await _store.GetHistoryAsync("MyTests.dll", CancellationToken.None);

        Assert.That(history, Is.Empty);
    }

    [Test]
    public async Task AppendAsync_ThenGetHistoryAsync_RoundTripsTheRun()
    {
        var run = CreateRun("MyTests.dll", "MyNamespace.MyTests.Foo", TestOutcome.Passed);

        await _store.AppendAsync(run, CancellationToken.None);
        var history = await _store.GetHistoryAsync("MyTests.dll", CancellationToken.None);

        Assert.That(history, Has.Count.EqualTo(1));
        Assert.That(history[0].Id, Is.EqualTo(run.Id));
        Assert.That(history[0].Results[0].TestCaseId, Is.EqualTo("MyNamespace.MyTests.Foo"));
        Assert.That(history[0].Results[0].Outcome, Is.EqualTo(TestOutcome.Passed));
    }

    [Test]
    public async Task AppendAsync_MultipleTimes_AccumulatesInOrder()
    {
        var first = CreateRun("MyTests.dll", "MyNamespace.MyTests.Foo", TestOutcome.Passed);
        var second = CreateRun("MyTests.dll", "MyNamespace.MyTests.Foo", TestOutcome.Failed);

        await _store.AppendAsync(first, CancellationToken.None);
        await _store.AppendAsync(second, CancellationToken.None);

        var history = await _store.GetHistoryAsync("MyTests.dll", CancellationToken.None);

        Assert.That(history, Has.Count.EqualTo(2));
        Assert.That(history[0].Id, Is.EqualTo(first.Id));
        Assert.That(history[1].Id, Is.EqualTo(second.Id));
    }

    [Test]
    public async Task History_IsIsolatedPerSuiteId()
    {
        var runA = CreateRun("SuiteA.dll", "A.Foo", TestOutcome.Passed);
        var runB = CreateRun("SuiteB.dll", "B.Foo", TestOutcome.Passed);

        await _store.AppendAsync(runA, CancellationToken.None);
        await _store.AppendAsync(runB, CancellationToken.None);

        var historyA = await _store.GetHistoryAsync("SuiteA.dll", CancellationToken.None);
        var historyB = await _store.GetHistoryAsync("SuiteB.dll", CancellationToken.None);

        Assert.That(historyA, Has.Count.EqualTo(1));
        Assert.That(historyB, Has.Count.EqualTo(1));
        Assert.That(historyA[0].Id, Is.EqualTo(runA.Id));
        Assert.That(historyB[0].Id, Is.EqualTo(runB.Id));
    }

    [Test]
    public async Task SuiteIdsWithInvalidFileNameCharacters_AreSanitizedButStillRoundTrip()
    {
        const string suiteId = "some/weird:suite*name";
        var run = CreateRun(suiteId, "Foo.Bar", TestOutcome.Passed);

        await _store.AppendAsync(run, CancellationToken.None);
        var history = await _store.GetHistoryAsync(suiteId, CancellationToken.None);

        Assert.That(history, Has.Count.EqualTo(1));
        Assert.That(history[0].SuiteId, Is.EqualTo(suiteId));
    }
}
