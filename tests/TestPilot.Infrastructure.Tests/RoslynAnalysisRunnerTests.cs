using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TestPilot.Infrastructure;

namespace TestPilot.Infrastructure.Tests;

public class RoslynAnalysisRunnerTests
{
    private const string Source = """
        using System.Threading;

        namespace MyProject.Tests
        {
            public class CalculatorTests
            {
                [NUnit.Framework.Test]
                public void Empty()
                {
                }

                [NUnit.Framework.Test]
                public void Slow()
                {
                    Thread.Sleep(1000);
                }
            }
        }
        """;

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

    private const string ForbiddenClassSource = """
        namespace MyProject.Tests
        {
            public class Forbidden
            {
            }
        }
        """;

    private static Compilation CreateCompilation(string? extraSource = null)
    {
        var trees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(Source) };

        if (extraSource is not null)
        {
            trees.Add(CSharpSyntaxTree.ParseText(extraSource));
        }

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(global::NUnit.Framework.TestAttribute).Assembly.Location));

        return CSharpCompilation.Create(
            "SampleAssembly",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    // Compiles PluginSource into a real DLL on disk and returns its path, so tests can exercise
    // AnalyzerPluginLoader/RoslynAnalysisRunner exactly the way a user's --analyzer-plugins path
    // would be loaded, rather than only testing against an in-memory Compilation.
    private static string BuildPluginDll()
    {
        var tree = CSharpSyntaxTree.ParseText(PluginSource);

        var trustedAssembliesPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator);

        var references = trustedAssembliesPaths
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(Compilation).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(CSharpCompilation).Assembly.Location));

        // Assembly.LoadFrom (used by AnalyzerPluginLoader) resolves by simple assembly name
        // within the default AssemblyLoadContext, so a name reused across tests in the same
        // process collides with "Assembly with same name is already loaded" - each call needs
        // its own unique name, not just a unique file path.
        var uniqueSuffix = Guid.NewGuid().ToString("N");

        var compilation = CSharpCompilation.Create(
            $"TestPluginAnalyzer_{uniqueSuffix}",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var dllPath = Path.Combine(Path.GetTempPath(), $"testpilot-plugin-{uniqueSuffix}.dll");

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
    public async Task AnalyzeAsync_NoDisabledRules_ReportsAllApplicableDiagnostics()
    {
        var diagnostics = await RoslynAnalysisRunner.AnalyzeAsync(CreateCompilation(), disabledRuleIds: [], pluginPaths: [], CancellationToken.None);

        Assert.That(diagnostics.Select(d => d.RuleId), Does.Contain("TP0001"));
        Assert.That(diagnostics.Select(d => d.RuleId), Does.Contain("TP0002"));
    }

    [Test]
    public async Task AnalyzeAsync_RuleDisabled_OmitsThatRuleButKeepsOthers()
    {
        var diagnostics = await RoslynAnalysisRunner.AnalyzeAsync(CreateCompilation(), disabledRuleIds: ["TP0001"], pluginPaths: [], CancellationToken.None);

        Assert.That(diagnostics.Select(d => d.RuleId), Does.Not.Contain("TP0001"));
        Assert.That(diagnostics.Select(d => d.RuleId), Does.Contain("TP0002"));
    }

    [Test]
    public async Task AnalyzeAsync_BothApplicableRulesDisabled_ReturnsEmpty()
    {
        var diagnostics = await RoslynAnalysisRunner.AnalyzeAsync(CreateCompilation(), disabledRuleIds: ["TP0001", "TP0002"], pluginPaths: [], CancellationToken.None);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AnalyzeAsync_WithPluginPath_IncludesPluginRuleAlongsideBuiltIns()
    {
        var pluginDllPath = BuildPluginDll();

        try
        {
            var diagnostics = await RoslynAnalysisRunner.AnalyzeAsync(
                CreateCompilation(ForbiddenClassSource),
                disabledRuleIds: [],
                pluginPaths: [pluginDllPath],
                CancellationToken.None);

            Assert.That(diagnostics.Select(d => d.RuleId), Does.Contain("PLUGIN001"));
            Assert.That(diagnostics.Select(d => d.RuleId), Does.Contain("TP0001"));
        }
        finally
        {
            TryDeleteFile(pluginDllPath);
        }
    }

    [Test]
    public async Task AnalyzeAsync_PluginRuleDisabled_OmitsPluginDiagnostic()
    {
        var pluginDllPath = BuildPluginDll();

        try
        {
            var diagnostics = await RoslynAnalysisRunner.AnalyzeAsync(
                CreateCompilation(ForbiddenClassSource),
                disabledRuleIds: ["PLUGIN001"],
                pluginPaths: [pluginDllPath],
                CancellationToken.None);

            Assert.That(diagnostics.Select(d => d.RuleId), Does.Not.Contain("PLUGIN001"));
        }
        finally
        {
            TryDeleteFile(pluginDllPath);
        }
    }
}
