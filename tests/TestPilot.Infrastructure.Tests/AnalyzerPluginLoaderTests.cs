using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TestPilot.Infrastructure;

namespace TestPilot.Infrastructure.Tests;

public class AnalyzerPluginLoaderTests
{
    private const string PluginSource = """
        using System.Collections.Immutable;
        using Microsoft.CodeAnalysis;
        using Microsoft.CodeAnalysis.CSharp;
        using Microsoft.CodeAnalysis.CSharp.Syntax;
        using Microsoft.CodeAnalysis.Diagnostics;

        namespace TestPlugin
        {
            [DiagnosticAnalyzer(LanguageNames.CSharp)]
            public sealed class ForbiddenClassNameAnalyzer : DiagnosticAnalyzer
            {
                public const string DiagnosticId = "PLUGIN001";

                private static readonly DiagnosticDescriptor Rule = new(
                    DiagnosticId,
                    "Forbidden class name",
                    "Class '{0}' has a forbidden name",
                    "Plugin.Test",
                    DiagnosticSeverity.Warning,
                    true);

                public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

                public override void Initialize(AnalysisContext context)
                {
                    context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                    context.EnableConcurrentExecution();
                    context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ClassDeclaration);
                }

                private static void Analyze(SyntaxNodeAnalysisContext context)
                {
                    var declaration = (ClassDeclarationSyntax)context.Node;

                    if (declaration.Identifier.Text == "Forbidden")
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation(), declaration.Identifier.Text));
                    }
                }
            }
        }
        """;

    private const string NoAnalyzerSource = """
        namespace NotAPlugin
        {
            public class JustARegularClass
            {
            }
        }
        """;

    private static string BuildPluginDll(string source, string assemblyName)
    {
        var tree = CSharpSyntaxTree.ParseText(source);

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(Compilation).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(CSharpCompilation).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var dllPath = Path.Combine(Path.GetTempPath(), $"testpilot-plugin-{Guid.NewGuid()}.dll");

        using (var stream = File.Create(dllPath))
        {
            var result = compilation.Emit(stream);

            if (!result.Success)
            {
                throw new InvalidOperationException(
                    "Failed to compile test plugin: " + string.Join(" | ", result.Diagnostics.Select(d => d.ToString())));
            }
        }

        return dllPath;
    }

    // Assembly.LoadFrom locks the DLL file for the rest of the process's lifetime, so once a
    // test's plugin has actually been loaded, deleting it afterward routinely fails in-process
    // (unlike the real CLI, which is a short-lived process per invocation). Best-effort only.
    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Test]
    public void LoadFrom_ValidPlugin_ReturnsItsAnalyzers()
    {
        var pluginDllPath = BuildPluginDll(PluginSource, "ValidPlugin");

        try
        {
            var analyzers = AnalyzerPluginLoader.LoadFrom([pluginDllPath]);

            Assert.That(analyzers, Has.Length.EqualTo(1));
            Assert.That(analyzers[0].SupportedDiagnostics.Select(d => d.Id), Does.Contain("PLUGIN001"));
        }
        finally
        {
            TryDeleteFile(pluginDllPath);
        }
    }

    [Test]
    public async Task LoadFrom_ValidPlugin_AnalyzerRunsAndProducesExpectedDiagnostic()
    {
        var pluginDllPath = BuildPluginDll(PluginSource, "RunnablePlugin");

        try
        {
            var analyzers = AnalyzerPluginLoader.LoadFrom([pluginDllPath]);

            const string source = """
                namespace SomeNamespace
                {
                    public class Forbidden
                    {
                    }
                }
                """;

            var tree = CSharpSyntaxTree.ParseText(source);
            var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
            var references = trustedAssembliesPaths.Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
            var compilation = CSharpCompilation.Create("Sample", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var compilationWithAnalyzers = compilation.WithAnalyzers(analyzers, options: null);
            var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();

            Assert.That(diagnostics.Select(d => d.Id), Does.Contain("PLUGIN001"));
        }
        finally
        {
            TryDeleteFile(pluginDllPath);
        }
    }

    [Test]
    public void LoadFrom_NonexistentPath_ThrowsDescriptiveException()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"testpilot-missing-plugin-{Guid.NewGuid()}.dll");

        var ex = Assert.Throws<InvalidOperationException>(() => AnalyzerPluginLoader.LoadFrom([missingPath]));
        Assert.That(ex!.Message, Does.Contain(missingPath));
    }

    [Test]
    public void LoadFrom_DllWithNoAnalyzers_ReturnsEmpty()
    {
        var dllPath = BuildPluginDll(NoAnalyzerSource, "NoAnalyzerPlugin");

        try
        {
            var analyzers = AnalyzerPluginLoader.LoadFrom([dllPath]);

            Assert.That(analyzers, Is.Empty);
        }
        finally
        {
            TryDeleteFile(dllPath);
        }
    }

    [Test]
    public void LoadFrom_NoPluginPaths_ReturnsEmpty()
    {
        var analyzers = AnalyzerPluginLoader.LoadFrom([]);

        Assert.That(analyzers, Is.Empty);
    }
}
