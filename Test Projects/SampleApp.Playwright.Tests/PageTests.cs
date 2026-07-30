using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace SampleApp.Playwright.Tests;

public class PageTests : PageTest
{
    [Test]
    public async Task SetsContent_TitleMatches()
    {
        await Page.SetContentAsync("<html><head><title>Hello</title></head><body>Hi</body></html>");

        await Expect(Page).ToHaveTitleAsync("Hello");
    }

    [Test]
    public async Task SlowNavigation_UsesHardCodedDelay()
    {
        // Routed through a helper that takes an IPage parameter directly, rather than the
        // ambient PageTest.Page property, so the Playwright analyzer (PW0001) - scoped to
        // methods with an explicit IPage parameter - actually sees it.
        await SetContentSlowlyAsync(Page);
    }

    private static async Task SetContentSlowlyAsync(IPage page)
    {
        await page.SetContentAsync("<html><body>Loading...</body></html>");

        // Deliberately a hard-coded delay instead of Playwright's auto-waiting or an explicit
        // wait/assertion API - demonstrates the Playwright analyzer (PW0001).
        await Task.Delay(2000);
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
