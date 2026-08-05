using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace TestPilot.Infrastructure;

/// <summary>
/// Loads third-party Roslyn <see cref="DiagnosticAnalyzer"/>s from local DLL paths the caller
/// explicitly configures (CLI flag or testpilot.json), the same way dotnet build/csc load
/// analyzer NuGet packages: <see cref="AnalyzerFileReference"/> is Roslyn's own public API for
/// this, not a hand-rolled mechanism. This only ever loads a path the caller specified - no URL
/// fetching, no package registry, no directory auto-discovery. Loading and running a
/// locally-specified plugin DLL carries the same trust model as installing any analyzer NuGet
/// package: the caller already decided to trust that file.
/// </summary>
public static class AnalyzerPluginLoader
{
    public static ImmutableArray<DiagnosticAnalyzer> LoadFrom(IReadOnlyCollection<string> pluginPaths)
    {
        if (pluginPaths.Count == 0)
        {
            return ImmutableArray<DiagnosticAnalyzer>.Empty;
        }

        var loader = new AnalyzerPluginAssemblyLoader();
        var analyzers = ImmutableArray.CreateBuilder<DiagnosticAnalyzer>();

        foreach (var path in pluginPaths)
        {
            var fullPath = Path.GetFullPath(path);

            if (!File.Exists(fullPath))
            {
                throw new InvalidOperationException($"Analyzer plugin not found: '{fullPath}'.");
            }

            var reference = new AnalyzerFileReference(fullPath, loader);
            var failures = new List<string>();
            reference.AnalyzerLoadFailed += (_, e) => failures.Add(e.Message);

            var loadedAnalyzers = reference.GetAnalyzersForAllLanguages();

            if (failures.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Failed to load analyzer plugin '{fullPath}': {string.Join(" | ", failures)}");
            }

            analyzers.AddRange(loadedAnalyzers);
        }

        return analyzers.ToImmutable();
    }

    private sealed class AnalyzerPluginAssemblyLoader : IAnalyzerAssemblyLoader
    {
        public void AddDependencyLocation(string fullPath)
        {
        }

        public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
    }
}
