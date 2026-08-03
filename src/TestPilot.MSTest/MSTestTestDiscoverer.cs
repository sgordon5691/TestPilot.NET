using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestPilot.Domain;

namespace TestPilot.MSTest;

/// <summary>
/// Finds MSTest <c>[TestMethod]</c>-attributed methods in a <see cref="Compilation"/> by
/// symbol. <c>[DataRow]</c>-driven methods are not yet discovered here, for the same reason
/// NUnit's <c>[TestCase]</c> and xUnit's <c>[Theory]</c> methods aren't: MSTest generates one
/// result per data row at runtime with its own naming, deferred until a consumer needs
/// source-level correlation for data-driven results.
/// </summary>
internal static class MSTestTestDiscoverer
{
    private const string TestMethodAttributeFullName = "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute";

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

                var isTestMethod = methodSymbol.GetAttributes()
                    .Any(a => a.AttributeClass?.ToDisplayString() == TestMethodAttributeFullName);

                if (!isTestMethod)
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
