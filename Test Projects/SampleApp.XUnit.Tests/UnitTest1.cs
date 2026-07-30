namespace SampleApp.XUnit.Tests;

public class CalculatorTests
{
    [Fact]
    public void Addition_ReturnsSum()
    {
        Assert.Equal(4, 2 + 2);
    }

    [Fact]
    public void Subtraction_ReturnsDifference()
    {
        Assert.Equal(2, 5 - 3);
    }

    [Fact]
    public void SlowOperation_CompletesEventually()
    {
        // Deliberately slow so TestPilot's SlowTestAnalyzer (SLOW001) and the Thread.Sleep
        // Roslyn analyzer (TP0002) both have something to flag.
        Thread.Sleep(200);
        Assert.True(true);
    }

    [Fact]
    public void FlakyOperation_SometimesFails()
    {
        // Deliberately non-deterministic (~50% pass/fail) so running "testpilot analyze" a
        // few times in a row demonstrates the FlakyTestAnalyzer (FLAKY001) picking it up once
        // history contains both outcomes.
        var isEven = DateTime.UtcNow.Ticks % 2 == 0;
        Assert.True(isEven);
    }

    [Fact]
    public void NotImplementedYet()
    {
        // Empty on purpose - demonstrates EmptyTestMethodAnalyzer (TP0001).
    }
}
