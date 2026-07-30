using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.EmptyTestMethodAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class EmptyTestMethodAnalyzerTests
{
    private static CSharpAnalyzerTest<EmptyTestMethodAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<EmptyTestMethodAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return test;
    }

    [Test]
    public async Task EmptyTestMethod_IsFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void {|#0:Add_ReturnsSum|}()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(EmptyTestMethodAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Add_ReturnsSum"));

        await test.RunAsync();
    }

    [Test]
    public async Task NonEmptyTestMethod_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void Add_ReturnsSum()
                    {
                        NUnit.Framework.Assert.That(1 + 1, NUnit.Framework.Is.EqualTo(2));
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task EmptyNonTestMethod_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    public void HelperMethod()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }
}
