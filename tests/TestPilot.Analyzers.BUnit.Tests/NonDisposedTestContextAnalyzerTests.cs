using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.BUnit.NonDisposedTestContextAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.BUnit.Tests;

public class NonDisposedTestContextAnalyzerTests
{
    // Minimal stubs of Bunit.BunitContext (current) and Bunit.TestContext (pre-2.9 name),
    // compiled alongside the sample source below, so the analyzer can be tested by symbol
    // name without a real Bunit package dependency.
    private const string TestContextStub = """
        namespace Bunit
        {
            public class BunitContext : System.IDisposable
            {
                public void Dispose() { }
            }

            public class TestContext : System.IDisposable
            {
                public void Dispose() { }
            }
        }
        """;

    private static CSharpAnalyzerTest<NonDisposedTestContextAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<NonDisposedTestContextAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.Sources.Add(TestContextStub);

        return test;
    }

    [Test]
    public async Task BareLocalTestContext_IsFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class ComponentTests
                {
                    public void RendersComponent()
                    {
                        var {|#0:ctx|} = new Bunit.TestContext();
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(NonDisposedTestContextAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("ctx"));

        await test.RunAsync();
    }

    [Test]
    public async Task BareLocalBunitContext_IsFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class ComponentTests
                {
                    public void RendersComponent()
                    {
                        var {|#0:ctx|} = new Bunit.BunitContext();
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(NonDisposedTestContextAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("ctx"));

        await test.RunAsync();
    }

    [Test]
    public async Task UsingDeclarationTestContext_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class ComponentTests
                {
                    public void RendersComponent()
                    {
                        using var ctx = new Bunit.TestContext();
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task UsingStatementTestContext_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class ComponentTests
                {
                    public void RendersComponent()
                    {
                        using (var ctx = new Bunit.TestContext())
                        {
                        }
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task UnrelatedLocalDeclaration_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class ComponentTests
                {
                    public void RendersComponent()
                    {
                        var value = 42;
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }
}
