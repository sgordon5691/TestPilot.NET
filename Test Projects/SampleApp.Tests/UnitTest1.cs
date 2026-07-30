using System.Threading;

namespace SampleApp.Tests;

public class CalculatorTests
{
    [Test]
    public void Addition_ReturnsSum()
    {
        Assert.That(2 + 2, Is.EqualTo(4));
    }

    [Test]
    public void Subtraction_ReturnsDifference()
    {
        Assert.That(5 - 3, Is.EqualTo(2));
    }

    [Test]
    public void SlowOperation_CompletesEventually()
    {
        // Deliberately slow so TestPilot's SlowTestAnalyzer (SLOW001) and the Thread.Sleep
        // Roslyn analyzer (TP0002) both have something to flag.
        Thread.Sleep(200);
        Assert.That(true, Is.True);
    }

    [Test]
    public void FlakyOperation_SometimesFails()
    {
        // Deliberately non-deterministic (~50% pass/fail) so running "testpilot analyze" a
        // few times in a row demonstrates the FlakyTestAnalyzer (FLAKY001) picking it up once
        // history contains both outcomes.
        var isEven = DateTime.UtcNow.Ticks % 2 == 0;
        Assert.That(isEven, Is.True);
    }

    [Test]
    public void NotImplementedYet()
    {
        // Empty on purpose - demonstrates EmptyTestMethodAnalyzer (TP0001).
    }
}
