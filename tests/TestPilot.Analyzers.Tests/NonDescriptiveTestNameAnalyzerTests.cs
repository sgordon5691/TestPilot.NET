using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.NonDescriptiveTestNameAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class NonDescriptiveTestNameAnalyzerTests
{
    private static CSharpAnalyzerTest<NonDescriptiveTestNameAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<NonDescriptiveTestNameAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return test;
    }

    [Test]
    public async Task GenericNumberedName_IsFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void {|#0:Test1|}()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(NonDescriptiveTestNameAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Test1"));

        await test.RunAsync();
    }

    [Test]
    public async Task BareGenericName_IsFlaggedCaseInsensitively()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void {|#0:TEST|}()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(NonDescriptiveTestNameAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("TEST"));

        await test.RunAsync();
    }

    [Test]
    public async Task DescriptiveName_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void Addition_ReturnsSum()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task GenericNamedNonTestMethod_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    public void Test1()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task GenericNamedXunitFactMethod_IsFlagged()
    {
        const string factAttributeStub = """
            namespace Xunit
            {
                public class FactAttribute : System.Attribute { }
            }
            """;

        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [Xunit.Fact]
                    public void {|#0:Test2|}()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.TestState.Sources.Add(factAttributeStub);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(NonDescriptiveTestNameAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Test2"));

        await test.RunAsync();
    }
}
