using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TestPilot.Analyzers;

/// <summary>
/// Shared "is this a test method" check for NUnit <c>[Test]</c>, xUnit <c>[Fact]</c>, and
/// MSTest <c>[TestMethod]</c>-attributed methods, by symbol rather than text, so analyzers
/// aren't fooled by unrelated attributes also named "Test".
/// </summary>
internal static class TestMethodSymbolExtensions
{
    private static readonly ImmutableArray<string> TestAttributeFullNames = ImmutableArray.Create(
        "NUnit.Framework.TestAttribute",
        "Xunit.FactAttribute",
        "Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute");

    public static bool IsTestMethod(this IMethodSymbol methodSymbol) => methodSymbol.GetAttributes()
        .Any(a => a.AttributeClass is { } attributeClass && TestAttributeFullNames.Contains(attributeClass.ToDisplayString()));
}
