using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.DuplicateTestAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class DuplicateTestAnalyzerTests
{
    private static CSharpAnalyzerTest<DuplicateTestAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<DuplicateTestAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return test;
    }

    [Test]
    public async Task IdenticalTestBodies_SecondIsFlaggedAsDuplicateOfFirst()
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

                    [NUnit.Framework.Test]
                    public void {|#0:Addition_ReturnsSum_Copy|}()
                    {
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(DuplicateTestAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Addition_ReturnsSum_Copy", "Addition_ReturnsSum"));

        await test.RunAsync();
    }

    [Test]
    public async Task DifferentTestBodies_AreNotFlagged()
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

                    [NUnit.Framework.Test]
                    public void Subtraction_ReturnsDifference()
                    {
                        NUnit.Framework.Assert.That(5 - 3, NUnit.Framework.Is.EqualTo(2));
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task TwoEmptyTestBodies_AreNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    [NUnit.Framework.Test]
                    public void NotImplementedYet()
                    {
                    }

                    [NUnit.Framework.Test]
                    public void AlsoNotImplementedYet()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task IdenticalXunitFactBodies_SecondIsFlagged()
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
                    public void Addition_ReturnsSum()
                    {
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }

                    [Xunit.Fact]
                    public void {|#0:Addition_ReturnsSum_Copy|}()
                    {
                        NUnit.Framework.Assert.That(2 + 2, NUnit.Framework.Is.EqualTo(4));
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.TestState.Sources.Add(factAttributeStub);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(DuplicateTestAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("Addition_ReturnsSum_Copy", "Addition_ReturnsSum"));

        await test.RunAsync();
    }
}
