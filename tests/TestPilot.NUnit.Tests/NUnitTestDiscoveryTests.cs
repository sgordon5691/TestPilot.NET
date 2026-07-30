using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TestPilot.NUnit;

namespace TestPilot.NUnit.Tests;

public class NUnitTestDiscoveryTests
{
    private const string SampleSource = """
        namespace MyProject.Tests
        {
            public class CalculatorTests
            {
                [NUnit.Framework.Test]
                public void Add_ReturnsSum()
                {
                }

                [NUnit.Framework.Test]
                public void Subtract_ReturnsDifference()
                {
                }

                // Not a test - should not be discovered.
                public void HelperMethod()
                {
                }

                // TestCase-only parameterized methods are not yet discovered (see
                // NUnitTestDiscoverer remarks) - should not be discovered either.
                [NUnit.Framework.TestCase(1, 2)]
                public void Multiply_ReturnsProduct(int a, int b)
                {
                }
            }
        }
        """;

    private static Compilation CreateSampleCompilation()
    {
        var tree = CSharpSyntaxTree.ParseText(SampleSource);

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return CSharpCompilation.Create(
            "SampleAssembly",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    [Test]
    public void DiscoverTests_FindsBareTestAttributedMethods()
    {
        var adapter = new NUnitTestFrameworkAdapter();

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
        var adapter = new NUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        var addTest = discovered.Single(t => t.Name == "Add_ReturnsSum");
        Assert.That(addTest.Id, Is.EqualTo("MyProject.Tests.CalculatorTests.Add_ReturnsSum"));
    }

    [Test]
    public void DiscoverTests_DoesNotDiscoverNonTestMethods()
    {
        var adapter = new NUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "HelperMethod"), Is.False);
    }

    [Test]
    public void DiscoverTests_DoesNotYetDiscoverTestCaseOnlyMethods()
    {
        var adapter = new NUnitTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "Multiply_ReturnsProduct"), Is.False);
    }
}
