using Bunit;

namespace SampleApp.BUnit.Tests;

public class GreetingTests
{
    [Test]
    public void RendersName_ShowsGreeting()
    {
        using var ctx = new Bunit.BunitContext();

        var component = ctx.Render<Greeting>(parameters => parameters.Add(p => p.Name, "World"));

        Assert.That(component.Markup, Does.Contain("Hello, World!"));
    }

    [Test]
    public void UndisposedTestContext_StillRenders()
    {
        // Deliberately not disposed - demonstrates the bUnit analyzer (BUNIT0001).
        var ctx = new Bunit.BunitContext();

        var component = ctx.Render<Greeting>(parameters => parameters.Add(p => p.Name, "bUnit"));

        Assert.That(component.Markup, Does.Contain("Hello, bUnit!"));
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
