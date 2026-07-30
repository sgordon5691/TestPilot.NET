using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.ThreadSleepAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class ThreadSleepAnalyzerTests
{
    private static CSharpAnalyzerTest<ThreadSleepAnalyzer, DefaultVerifier> CreateTest(string source) => new()
    {
        TestCode = source,
        ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
    };

    [Test]
    public async Task ThreadSleepCall_IsFlagged()
    {
        const string source = """
            using System.Threading;

            namespace MyProject.Tests
            {
                public class SlowHelper
                {
                    public void WaitABit()
                    {
                        {|#0:Thread.Sleep(1000)|};
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(VerifyCS.Diagnostic(ThreadSleepAnalyzer.DiagnosticId).WithLocation(0));

        await test.RunAsync();
    }

    [Test]
    public async Task NoThreadSleepCall_IsNotFlagged()
    {
        const string source = """
            using System.Threading.Tasks;

            namespace MyProject.Tests
            {
                public class FastHelper
                {
                    public async Task WaitABitAsync()
                    {
                        await Task.Delay(1000);
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }
}
