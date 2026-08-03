using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestPilot.Domain;

namespace TestPilot.NUnit;

/// <summary>
/// Finds NUnit <c>[Test]</c>-attributed methods in a <see cref="Compilation"/> by symbol,
/// not by attribute name text, so it isn't fooled by unrelated attributes also named "Test".
///
/// Parameterized methods (<c>[TestCase(...)]</c> without a bare <c>[Test]</c>) are not yet
/// discovered here: NUnit generates one result per argument combination at runtime, and
/// reproducing its exact fullname formatting for arbitrary argument types is deferred until
/// a consumer actually needs source-level correlation for parameterized results.
/// </summary>
internal static class NUnitTestDiscoverer
{
    private const string TestAttributeFullName = "NUnit.Framework.TestAttribute";

    public static IReadOnlyList<TestCase> Discover(Compilation compilation)
    {
        var discovered = new List<TestCase>();

        foreach (var tree in compilation.SyntaxTrees)
        {
            var semanticModel = compilation.GetSemanticModel(tree);

            foreach (var methodDeclaration in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (semanticModel.GetDeclaredSymbol(methodDeclaration) is not IMethodSymbol methodSymbol)
                {
                    continue;
                }

                var isTest = methodSymbol.GetAttributes()
                    .Any(a => a.AttributeClass?.ToDisplayString() == TestAttributeFullName);

                if (!isTest)
                {
                    continue;
                }

                var fullyQualifiedName = $"{methodSymbol.ContainingType.ToDisplayString()}.{methodSymbol.Name}";

                discovered.Add(new TestCase
                {
                    Id = fullyQualifiedName,
                    Name = methodSymbol.Name,
                    FullyQualifiedName = fullyQualifiedName,
                    FilePath = tree.FilePath,
                });
            }
        }

        return discovered;
    }
}
