using System.Threading;
using System.Threading.Tasks;

namespace SampleNUnitProject;

/// <summary>
/// Deliberately exercises every diagnostic source TestPilot's pipeline understands: a passing
/// test, a failing+slow test with a Thread.Sleep call (SLOW001, TP0002), a skipped test, an
/// empty test (TP0001), a generically-named test (TP0003), static mutable state (TP0004), a
/// duplicate test body (TP0005), and an async void test (TP0006). Used by
/// TestPilot.Cli.IntegrationTests as a real, compilable end-to-end fixture - do not "fix" any
/// of these, they're the point.
/// </summary>
public class Tests
{
    private static int Counter;

    [Test]
    public void Passes()
    {
        Assert.That(1 + 1, Is.EqualTo(2));
    }

    [Test]
    public void Passes_Copy()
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

    [Test]
    public void Test1()
    {
        Counter++;
        Assert.That(Counter, Is.GreaterThan(0));
    }

    // NUnit.Analyzers' own NUnit1012 already treats "async void" as a build error, which is
    // exactly the anti-pattern TestPilot's TP0006 also flags - suppressed here so this fixture
    // can still compile and demonstrate TP0006 end-to-end.
#pragma warning disable NUnit1012
    [Test]
    public async void AsyncVoidTest()
    {
        await Task.Delay(1);
    }
#pragma warning restore NUnit1012
}
