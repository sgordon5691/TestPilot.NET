using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.Playwright.HardCodedDelayAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Playwright.Tests;

public class HardCodedDelayAnalyzerTests
{
    // A minimal stub of Microsoft.Playwright.IPage, compiled alongside the sample source below,
    // so the analyzer can be tested by symbol name without a real Playwright package dependency.
    private const string PageStub = """
        namespace Microsoft.Playwright
        {
            public interface IPage { }
        }
        """;

    private static CSharpAnalyzerTest<HardCodedDelayAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<HardCodedDelayAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.Sources.Add(PageStub);

        return test;
    }

    [Test]
    public async Task TaskDelayInPageTestMethod_IsFlagged()
    {
        const string source = """
            using System.Threading.Tasks;
            using Microsoft.Playwright;

            namespace MyProject.Tests
            {
                public class LoginTests
                {
                    public async Task SignsInAsync(IPage page)
                    {
                        await {|#0:Task.Delay(2000)|};
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(VerifyCS.Diagnostic(HardCodedDelayAnalyzer.DiagnosticId).WithLocation(0));

        await test.RunAsync();
    }

    [Test]
    public async Task TaskDelayWithoutPageParameter_IsNotFlagged()
    {
        const string source = """
            using System.Threading.Tasks;

            namespace MyProject.Tests
            {
                public class LoginTests
                {
                    public async Task SignsInAsync()
                    {
                        await Task.Delay(2000);
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task NoTaskDelayCall_IsNotFlagged()
    {
        const string source = """
            using System.Threading.Tasks;
            using Microsoft.Playwright;

            namespace MyProject.Tests
            {
                public class LoginTests
                {
                    public async Task SignsInAsync(IPage page)
                    {
                        await Task.Yield();
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }
}
