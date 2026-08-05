using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TestPilot.Domain;
using TestPilot.Infrastructure;

namespace TestPilot.Infrastructure.Tests;

public class TestImpactAnalyzerTests
{
    private const string TestsSource = """
        namespace MyProject.Tests
        {
            public class CalculatorTests
            {
                public void CallsChangedHelperDirectly_IsImpacted()
                {
                    HelperA.MethodA();
                }

                public void CallsHelperThatCallsChanged_IsImpactedTransitively()
                {
                    HelperB.MethodB();
                }

                public void CallsUnrelatedHelper_IsNotImpacted()
                {
                    HelperC.MethodC();
                }

                public void RecursivePairReachingChanged_IsImpacted()
                {
                    RecursivePair.RecursiveA();
                }

                public void RecursivePairNotReachingChanged_IsNotImpacted()
                {
                    PureCyclePair.RecursiveX();
                }
            }
        }
        """;

    private const string HelperASource = """
        namespace MyProject.Tests
        {
            public static class HelperA
            {
                public static void MethodA()
                {
                }
            }
        }
        """;

    private const string HelperBSource = """
        namespace MyProject.Tests
        {
            public static class HelperB
            {
                public static void MethodB()
                {
                    HelperA.MethodA();
                }
            }
        }
        """;

    private const string HelperCSource = """
        namespace MyProject.Tests
        {
            public static class HelperC
            {
                public static void MethodC()
                {
                }
            }
        }
        """;

    private const string RecursiveHelpersSource = """
        namespace MyProject.Tests
        {
            public static class RecursivePair
            {
                public static void RecursiveA()
                {
                    RecursiveB();
                }

                public static void RecursiveB()
                {
                    RecursiveA();
                    HelperA.MethodA();
                }
            }

            public static class PureCyclePair
            {
                public static void RecursiveX()
                {
                    RecursiveY();
                }

                public static void RecursiveY()
                {
                    RecursiveX();
                }
            }
        }
        """;

    private static readonly string[] TestMethodNames =
    [
        "CallsChangedHelperDirectly_IsImpacted",
        "CallsHelperThatCallsChanged_IsImpactedTransitively",
        "CallsUnrelatedHelper_IsNotImpacted",
        "RecursivePairReachingChanged_IsImpacted",
        "RecursivePairNotReachingChanged_IsNotImpacted",
    ];

    private static (Compilation Compilation, IReadOnlyList<TestCase> TestCases) CreateSample()
    {
        var trees = new[]
        {
            CSharpSyntaxTree.ParseText(TestsSource, path: "Tests.cs"),
            CSharpSyntaxTree.ParseText(HelperASource, path: "HelperA.cs"),
            CSharpSyntaxTree.ParseText(HelperBSource, path: "HelperB.cs"),
            CSharpSyntaxTree.ParseText(HelperCSource, path: "HelperC.cs"),
            CSharpSyntaxTree.ParseText(RecursiveHelpersSource, path: "Recursive.cs"),
        };

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path));

        var compilation = CSharpCompilation.Create(
            "SampleAssembly",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var testCases = TestMethodNames
            .Select(name =>
            {
                var fullyQualifiedName = $"MyProject.Tests.CalculatorTests.{name}";
                return new TestCase
                {
                    Id = fullyQualifiedName,
                    Name = name,
                    FullyQualifiedName = fullyQualifiedName,
                    FilePath = Path.GetFullPath("Tests.cs"),
                };
            })
            .ToList();

        return (compilation, testCases);
    }

    [Test]
    public void FindImpactedTests_DirectCallToChangedHelper_IsImpacted()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("HelperA.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Contain("CallsChangedHelperDirectly_IsImpacted"));
    }

    [Test]
    public void FindImpactedTests_TransitiveCallThroughUnchangedHelper_IsImpacted()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("HelperA.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Contain("CallsHelperThatCallsChanged_IsImpactedTransitively"));
    }

    [Test]
    public void FindImpactedTests_NoPathToChangedCode_IsNotImpacted()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("HelperA.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Not.Contain("CallsUnrelatedHelper_IsNotImpacted"));
    }

    [Test]
    public void FindImpactedTests_MutualRecursionEventuallyReachingChangedCode_IsImpacted()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("HelperA.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Contain("RecursivePairReachingChanged_IsImpacted"));
    }

    [Test]
    public void FindImpactedTests_PureCycleWithNoPathToChangedCode_IsNotImpactedAndDoesNotHang()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("HelperA.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Not.Contain("RecursivePairNotReachingChanged_IsNotImpacted"));
    }

    [Test]
    public void FindImpactedTests_TestsOwnFileChanged_AllTestsInFileAreImpacted()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("Tests.cs")]);

        Assert.That(impacted, Has.Count.EqualTo(testCases.Count));
    }

    [Test]
    public void FindImpactedTests_NoChangedFiles_ReturnsEmpty()
    {
        var (compilation, testCases) = CreateSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, []);

        Assert.That(impacted, Is.Empty);
    }

    // Cross-project scenario: the test project references a "mid" production project, which in
    // turn references a "deep" one - three separate Compilations chained via
    // CompilationReference, matching what MSBuildWorkspace produces for a real ProjectReference
    // chain. Confirms BuildTreeOwnerMap's BFS walks more than one hop, not just the immediate
    // reference.

    private const string ProductionDeepSource = """
        namespace Production
        {
            public static class DeepHelper
            {
                public static void DeepMethod()
                {
                }
            }
        }
        """;

    private const string ProductionMidSource = """
        namespace Production
        {
            public static class MidHelper
            {
                public static void MidMethod()
                {
                    DeepHelper.DeepMethod();
                }
            }
        }
        """;

    private const string CrossProjectTestsSource = """
        namespace MyProject.Tests
        {
            public class ProductionTests
            {
                public void CallsProductionMethod_IsImpactedAcrossProjectReference()
                {
                    Production.MidHelper.MidMethod();
                }

                public void CallsNothingProductionRelated_IsNotImpacted()
                {
                }
            }
        }
        """;

    private static (Compilation Compilation, IReadOnlyList<TestCase> TestCases) CreateCrossProjectSample()
    {
        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);
        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();

        var deepTree = CSharpSyntaxTree.ParseText(ProductionDeepSource, path: "DeepHelper.cs");
        var deepCompilation = CSharpCompilation.Create(
            "ProductionDeep",
            [deepTree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var midTree = CSharpSyntaxTree.ParseText(ProductionMidSource, path: "MidHelper.cs");
        var midCompilation = CSharpCompilation.Create(
            "ProductionMid",
            [midTree],
            references.Append(deepCompilation.ToMetadataReference()),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var testsTree = CSharpSyntaxTree.ParseText(CrossProjectTestsSource, path: "ProductionTests.cs");
        var testsCompilation = CSharpCompilation.Create(
            "ProductionTests",
            [testsTree],
            references.Append(midCompilation.ToMetadataReference()),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var testMethodNames = new[]
        {
            "CallsProductionMethod_IsImpactedAcrossProjectReference",
            "CallsNothingProductionRelated_IsNotImpacted",
        };

        var testCases = testMethodNames
            .Select(name =>
            {
                var fullyQualifiedName = $"MyProject.Tests.ProductionTests.{name}";
                return new TestCase
                {
                    Id = fullyQualifiedName,
                    Name = name,
                    FullyQualifiedName = fullyQualifiedName,
                    FilePath = Path.GetFullPath("ProductionTests.cs"),
                };
            })
            .ToList();

        return (testsCompilation, testCases);
    }

    [Test]
    public void FindImpactedTests_ChangedFileInReferencedProject_ImpactsCallerAcrossProjectReference()
    {
        var (compilation, testCases) = CreateCrossProjectSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("DeepHelper.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Contain("CallsProductionMethod_IsImpactedAcrossProjectReference"));
    }

    [Test]
    public void FindImpactedTests_ChangedFileInReferencedProject_DoesNotImpactUnrelatedTest()
    {
        var (compilation, testCases) = CreateCrossProjectSample();

        var impacted = TestImpactAnalyzer.FindImpactedTests(compilation, testCases, [Path.GetFullPath("DeepHelper.cs")]);

        Assert.That(impacted.Select(t => t.Name), Does.Not.Contain("CallsNothingProductionRelated_IsNotImpacted"));
    }
}
