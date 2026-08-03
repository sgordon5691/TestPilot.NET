using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.AsyncVoidTestMethodAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class AsyncVoidTestMethodAnalyzerTests
{
    private static CSharpAnalyzerTest<AsyncVoidTestMethodAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<AsyncVoidTestMethodAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return test;
    }

    [Test]
    public async Task AsyncVoidTestMethod_IsFlagged()
    {
        const string source = """
            using System.Threading.Tasks;

            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public async void {|#0:Addition_ReturnsSum|}()
                    {
                        await Task.Delay(1);
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(AsyncVoidTestMethodAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Addition_ReturnsSum"));

        await test.RunAsync();
    }

    [Test]
    public async Task AsyncTaskTestMethod_IsNotFlagged()
    {
        const string source = """
            using System.Threading.Tasks;

            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public async Task Addition_ReturnsSum()
                    {
                        await Task.Delay(1);
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task SynchronousVoidTestMethod_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void Addition_ReturnsSum()
                    {
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task AsyncVoidXunitFactMethod_IsFlagged()
    {
        const string factAttributeStub = """
            namespace Xunit
            {
                public class FactAttribute : System.Attribute { }
            }
            """;

        const string source = """
            using System.Threading.Tasks;

            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [Xunit.Fact]
                    public async void {|#0:Addition_ReturnsSum|}()
                    {
                        await Task.Delay(1);
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.TestState.Sources.Add(factAttributeStub);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(AsyncVoidTestMethodAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Addition_ReturnsSum"));

        await test.RunAsync();
    }
}
