using System.Threading;

namespace SampleNUnitProject;

/// <summary>
/// Deliberately exercises every diagnostic source TestPilot's pipeline understands: a
/// passing test, a failing+slow test with a Thread.Sleep call (SLOW001, TP0002), a skipped
/// test, and an empty test (TP0001). Used by TestPilot.Cli.IntegrationTests as a real,
/// compilable end-to-end fixture - do not "fix" the failure/sleep/empty body, they're the point.
/// </summary>
public class Tests
{
    [Test]
    public void Passes()
    {
        Assert.That(1 + 1, Is.EqualTo(2));
    }

    [Test]
    public void Fails()
    {
        Thread.Sleep(50);
        Assert.That(1 + 1, Is.EqualTo(3));
    }

    [Test]
    public void Skipped()
    {
        Assert.Ignore("not relevant");
    }

    [Test]
    public void Empty()
    {
    }
}
