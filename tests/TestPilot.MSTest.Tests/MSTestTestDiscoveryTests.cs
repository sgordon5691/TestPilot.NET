using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TestPilot.MSTest;

namespace TestPilot.MSTest.Tests;

public class MSTestTestDiscoveryTests
{
    // A minimal stub of MSTest's TestMethodAttribute, compiled alongside the sample source
    // below, so discovery can be tested by symbol name without a real MSTest.TestFramework
    // package dependency.
    private const string TestMethodAttributeStub = """
        namespace Microsoft.VisualStudio.TestTools.UnitTesting
        {
            public class TestMethodAttribute : System.Attribute { }
            public class DataRowAttribute : System.Attribute
            {
                public DataRowAttribute(params object[] values) { }
            }
        }
        """;

    private const string SampleSource = """
        namespace MyProject.Tests
        {
            public class CalculatorTests
            {
                [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]
                public void Add_ReturnsSum()
                {
                }

                [Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod]
                public void Subtract_ReturnsDifference()
                {
                }

                // Not a test - should not be discovered.
                public void HelperMethod()
                {
                }

                // DataRow-only data-driven methods are not yet discovered (see
                // MSTestTestDiscoverer remarks) - should not be discovered either.
                [Microsoft.VisualStudio.TestTools.UnitTesting.DataRow(1, 2)]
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
            CSharpSyntaxTree.ParseText(TestMethodAttributeStub),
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
    public void DiscoverTests_FindsTestMethodAttributedMethods()
    {
        var adapter = new MSTestTestFrameworkAdapter();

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
        var adapter = new MSTestTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        var addTest = discovered.Single(t => t.Name == "Add_ReturnsSum");
        Assert.That(addTest.Id, Is.EqualTo("MyProject.Tests.CalculatorTests.Add_ReturnsSum"));
    }

    [Test]
    public void DiscoverTests_DoesNotDiscoverNonTestMethods()
    {
        var adapter = new MSTestTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "HelperMethod"), Is.False);
    }

    [Test]
    public void DiscoverTests_DoesNotYetDiscoverDataRowOnlyMethods()
    {
        var adapter = new MSTestTestFrameworkAdapter();

        var discovered = adapter.DiscoverTests(CreateSampleCompilation());

        Assert.That(discovered.Any(t => t.Name == "Multiply_ReturnsProduct"), Is.False);
    }
}
