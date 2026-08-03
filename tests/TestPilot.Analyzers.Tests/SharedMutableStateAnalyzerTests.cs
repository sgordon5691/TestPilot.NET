using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerVerifier<
    TestPilot.Analyzers.SharedMutableStateAnalyzer,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier>;

namespace TestPilot.Analyzers.Tests;

public class SharedMutableStateAnalyzerTests
{
    private static CSharpAnalyzerTest<SharedMutableStateAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<SharedMutableStateAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return test;
    }

    [Test]
    public async Task StaticMutableFieldInTestClass_IsFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    private static int {|#0:_counter|};

                    [NUnit.Framework.Test]
                    public void Addition_ReturnsSum()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(SharedMutableStateAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("_counter"));

        await test.RunAsync();
    }

    [Test]
    public async Task StaticReadonlyFieldInTestClass_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    private static readonly int Max = 10;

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
    public async Task ConstFieldInTestClass_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorTests
                {
                    private const int Max = 10;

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
    public async Task StaticMutableFieldInNonTestClass_IsNotFlagged()
    {
        const string source = """
            namespace MyProject.Tests
            {
                public class CalculatorHelpers
                {
                    private static int _counter;
                }
            }
            """;

        var test = CreateTest(source);

        await test.RunAsync();
    }

    [Test]
    public async Task StaticMutableFieldInXunitTestClass_IsFlagged()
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
                    private static int {|#0:_counter|};

                    [Xunit.Fact]
                    public void Addition_ReturnsSum()
                    {
                    }
                }
            }
            """;

        var test = CreateTest(source);
        test.TestState.Sources.Add(factAttributeStub);
        test.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(SharedMutableStateAnalyzer.DiagnosticId)
                .WithLocation(0)
                .WithArguments("_counter"));

        await test.RunAsync();
    }
}
