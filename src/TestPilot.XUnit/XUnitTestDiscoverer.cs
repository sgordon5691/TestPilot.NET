using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestPilot.Domain;

namespace TestPilot.XUnit;

/// <summary>
/// Finds xUnit <c>[Fact]</c>-attributed methods in a <see cref="Compilation"/> by symbol.
///
/// <c>[Theory]</c>-attributed methods are not yet discovered here, for the same reason NUnit's
/// <c>[TestCase]</c> methods aren't: xUnit generates one result per data-row at runtime with
/// its own display-name formatting, and reproducing that exactly is deferred until a consumer
/// needs source-level correlation for data-driven results.
/// </summary>
internal static class XUnitTestDiscoverer
{
    private const string FactAttributeFullName = "Xunit.FactAttribute";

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

                var isFact = methodSymbol.GetAttributes()
                    .Any(a => a.AttributeClass?.ToDisplayString() == FactAttributeFullName);

                if (!isFact)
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
