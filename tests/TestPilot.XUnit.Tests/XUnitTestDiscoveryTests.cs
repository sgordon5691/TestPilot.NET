using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TestPilot.XUnit;

namespace TestPilot.XUnit.Tests;

public class XUnitTestDiscoveryTests
{
    // A minimal stub of Xunit.FactAttribute, compiled alongside the sample source below, so
    // discovery can be tested by symbol name without a real xunit package dependency.
    private const string FactAttributeStub = """
        namespace Xunit
        {
            public class FactAttribute : System.Attribute { }
            public class TheoryAttribute : System.Attribute { }
        }
        """;

    private const string SampleSource = """
        namespace MyProject.Tests
        {
            public class CalculatorTests
            {
                [Xunit.Fact]
                public void Add_ReturnsSum()
                {
                }

                [Xunit.Fact]
                public void Subtract_ReturnsDifference()
                {
                }

                // Not a test - should not be discovered.
                public void HelperMethod()
                {
                }

                // Theory-only data-driven methods are not yet discovered (see
                // XUnitTestDiscoverer remarks) - should not be discovered either.
                [Xunit.Theory]
                public void Multiply_ReturnsProduct(int a, int b)
                {
                }
            }
        }
        """;

    private static Compilation CreateSampleCompilation()
    {
        var trees = new[]
        {
            CSharpSyntaxTree.ParseText(FactAttributeStub),
            CSharpSyntaxTree.ParseText(SampleSource),
        };

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths.Select(path => (MetadataReference)MetadataReference.CreateFromFile(path));

        return CSharpCompilation.Create(
            "SampleAssembly",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    [Test]
    public void DiscoverTests_FindsFactAttributedMethods()
    {
        var adapter = new XUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(
            discovered.Select(t => t.FullyQualifiedName),
            Is.EquivalentTo(new[]
            {
                "MyProject.Tests.CalculatorTests.Add_ReturnsSum",
                "MyProject.Tests.CalculatorTests.Subtract_ReturnsDifference",
            }));
    }

    [Test]
    public void DiscoverTests_UsesFullyQualifiedNameAsId()
    {
        var adapter = new XUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        var addTest = discovered.Single(t => t.Name == "Add_ReturnsSum");
        Assert.That(addTest.Id, Is.EqualTo("MyProject.Tests.CalculatorTests.Add_ReturnsSum"));
    }

    [Test]
    public void DiscoverTests_DoesNotDiscoverNonTestMethods()
    {
        var adapter = new XUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "HelperMethod"), Is.False);
    }

    [Test]
    public void DiscoverTests_DoesNotYetDiscoverTheoryOnlyMethods()
    {
        var adapter = new XUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "Multiply_ReturnsProduct"), Is.False);
    }
}
