namespace SampleApp.MSTest.Tests;

[TestClass]
public sealed class CalculatorTests
{
    [TestMethod]
    public void Addition_ReturnsSum()
    {
        Assert.AreEqual(4, 2 + 2);
    }

    [TestMethod]
    public void Subtraction_ReturnsDifference()
    {
        Assert.AreEqual(2, 5 - 3);
    }

    [TestMethod]
    public void SlowOperation_CompletesEventually()
    {
        // Deliberately slow so TestPilot's SlowTestAnalyzer (SLOW001) and the Thread.Sleep
        // Roslyn analyzer (TP0002) both have something to flag.
        Thread.Sleep(200);
        Assert.IsTrue(true);
    }

    [TestMethod]
    public void FlakyOperation_SometimesFails()
    {
        // Deliberately non-deterministic (~50% pass/fail) so running "testpilot analyze" a
        // few times in a row demonstrates the FlakyTestAnalyzer (FLAKY001) picking it up once
        // history contains both outcomes.
        var isEven = DateTime.UtcNow.Ticks % 2 == 0;
        Assert.IsTrue(isEven);
    }

    [TestMethod]
    public void NotImplementedYet()
    {
        // Empty on purpose - demonstrates EmptyTestMethodAnalyzer (TP0001).
    }
}
