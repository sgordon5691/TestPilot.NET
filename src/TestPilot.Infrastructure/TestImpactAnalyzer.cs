using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestPilot.Domain;

namespace TestPilot.Infrastructure;

/// <summary>
/// Maps changed source files to the tests actually affected by them, by walking the call graph
/// outward from each test method: a test is impacted if it's declared in a changed file, or if
/// it transitively calls/references (any depth) a method, property, field, or type that's
/// declared in one - including across a <c>ProjectReference</c> to a separate production
/// project, since MSBuildWorkspace resolves those as a <see cref="CompilationReference"/> with
/// full source, not just compiled metadata. Reachability is memoized per symbol with an
/// in-progress marker so cycles and recursive methods can't cause infinite recursion - a symbol
/// only reachable via a path through itself is treated as not reaching, unless some other path
/// proves it does.
/// </summary>
public static class TestImpactAnalyzer
{
    public static IReadOnlyList<TestCase> FindImpactedTests(
        Compilation compilation,
        IReadOnlyList<TestCase> testCases,
        IReadOnlyList<string> changedFilePaths)
    {
        var changedTreePaths = new HashSet<string>(
            changedFilePaths.Select(Path.GetFullPath),
            StringComparer.OrdinalIgnoreCase);

        var treeOwners = BuildTreeOwnerMap(compilation);

        var reachability = new Dictionary<ISymbol, bool>(SymbolEqualityComparer.Default);
        var inProgress = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        bool IsDeclaredInChangedFile(ISymbol symbol) => symbol.DeclaringSyntaxReferences
            .Any(r => changedTreePaths.Contains(Path.GetFullPath(r.SyntaxTree.FilePath)));

        IEnumerable<ISymbol> GetCallees(ISymbol symbol)
        {
            foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
            {
                var tree = syntaxRef.SyntaxTree;

                if (!treeOwners.TryGetValue(tree, out var owningCompilation))
                {
                    continue;
                }

                var semanticModel = owningCompilation.GetSemanticModel(tree);

                foreach (var descendant in syntaxRef.GetSyntax().DescendantNodes())
                {
                    if (descendant is not (InvocationExpressionSyntax or ObjectCreationExpressionSyntax
                        or IdentifierNameSyntax or MemberAccessExpressionSyntax))
                    {
                        continue;
                    }

                    var calleeSymbol = semanticModel.GetSymbolInfo(descendant).Symbol;

                    if (calleeSymbol is not null && calleeSymbol.Locations.Any(l => l.IsInSource))
                    {
                        yield return calleeSymbol;
                    }
                }
            }
        }

        // Only methods, properties, fields, and events have a body/initializer worth walking
        // for further outgoing edges. Recursing into a referenced *type's* full declaration
        // would wrongly treat "references type T" as "calls every method T declares".
        bool HasCallableBody(ISymbol symbol) =>
            symbol.Kind is SymbolKind.Method or SymbolKind.Property or SymbolKind.Field or SymbolKind.Event;

        bool CanReachChangedCode(ISymbol symbol)
        {
            if (reachability.TryGetValue(symbol, out var cached))
            {
                return cached;
            }

            if (IsDeclaredInChangedFile(symbol))
            {
                reachability[symbol] = true;
                return true;
            }

            if (!HasCallableBody(symbol) || !inProgress.Add(symbol))
            {
                return false;
            }

            try
            {
                var result = GetCallees(symbol).Any(CanReachChangedCode);
                reachability[symbol] = result;
                return result;
            }
            finally
            {
                inProgress.Remove(symbol);
            }
        }

        var impacted = new List<TestCase>();

        foreach (var testCase in testCases)
        {
            if (changedTreePaths.Contains(Path.GetFullPath(testCase.FilePath)))
            {
                impacted.Add(testCase);
                continue;
            }

            var methodSymbol = FindMethodSymbol(compilation, testCase.FullyQualifiedName);

            if (methodSymbol is not null && CanReachChangedCode(methodSymbol))
            {
                impacted.Add(testCase);
            }
        }

        return impacted;
    }

    // A symbol's DeclaringSyntaxReferences can point into a referenced project's own
    // Compilation (via a CompilationReference, produced when the test project has a
    // ProjectReference), not just the root compilation - GetSemanticModel only works when
    // called on the Compilation that actually owns the tree, so this maps every reachable tree
    // (root plus every transitively-referenced CompilationReference.Compilation) to its owner.
    private static Dictionary<SyntaxTree, Compilation> BuildTreeOwnerMap(Compilation root)
    {
        var map = new Dictionary<SyntaxTree, Compilation>();
        var visited = new HashSet<Compilation>();
        var queue = new Queue<Compilation>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (!visited.Add(current))
            {
                continue;
            }

            foreach (var tree in current.SyntaxTrees)
            {
                map.TryAdd(tree, current);
            }

            foreach (var reference in current.References.OfType<CompilationReference>())
            {
                queue.Enqueue(reference.Compilation);
            }
        }

        return map;
    }

    private static IMethodSymbol? FindMethodSymbol(Compilation compilation, string fullyQualifiedName)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            var semanticModel = compilation.GetSemanticModel(tree);

            foreach (var methodDeclaration in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (semanticModel.GetDeclaredSymbol(methodDeclaration) is not IMethodSymbol methodSymbol)
                {
                    continue;
                }

                var candidateFullyQualifiedName = $"{methodSymbol.ContainingType.ToDisplayString()}.{methodSymbol.Name}";

                if (candidateFullyQualifiedName == fullyQualifiedName)
                {
                    return methodSymbol;
                }
            }
        }

        return null;
    }
}
