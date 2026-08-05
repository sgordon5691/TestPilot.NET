using System.Text.Json;

namespace TestPilot.Cli.IntegrationTests;

/// <summary>
/// End-to-end regression coverage for "testpilot analyze": generates a fresh NUnit3 result
/// file from the real <see cref="Fixtures"/> sample project at setup time, then spawns the
/// built Cli against it, exercising the full discover -> parse -> analyze -> report pipeline.
/// </summary>
public class AnalyzeCommandIntegrationTests
{
    private static readonly string RepoRoot = CliProcess.FindRepoRoot();

    private static readonly string FixtureProjectPath = Path.Combine(
        RepoRoot, "tests", "TestPilot.Cli.IntegrationTests", "Fixtures", "SampleNUnitProject", "SampleNUnitProject.csproj");

    private string _resultXmlPath = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _resultXmlPath = Path.Combine(Path.GetTempPath(), $"testpilot-it-result-{Guid.NewGuid()}.xml");

        var (_, _, stdErr) = await CliProcess.RunDotnetAsync(
            null, "test", FixtureProjectPath, "--logger", $"nunit;LogFilePath={_resultXmlPath}");

        // The fixture project deliberately contains a failing test, so "dotnet test" itself
        // exits non-zero; only the result file's existence indicates setup actually worked.
        Assert.That(File.Exists(_resultXmlPath), Is.True, $"NUnit result file was not produced. stderr: {stdErr}");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (File.Exists(_resultXmlPath))
        {
            File.Delete(_resultXmlPath);
        }
    }

    private static string NewHistoryDir() =>
        Path.Combine(Path.GetTempPath(), "testpilot-it-history", Guid.NewGuid().ToString());

    private const string PluginProjectFileContents = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>netstandard2.0</TargetFramework>
            <LangVersion>latest</LangVersion>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.11.0" PrivateAssets="all" />
          </ItemGroup>

        </Project>
        """;

    private const string PluginAnalyzerSource = """
        using System.Collections.Immutable;
        using Microsoft.CodeAnalysis;
        using Microsoft.CodeAnalysis.CSharp;
        using Microsoft.CodeAnalysis.CSharp.Syntax;
        using Microsoft.CodeAnalysis.Diagnostics;

        namespace TestPlugin
        {
            [DiagnosticAnalyzer(LanguageNames.CSharp)]
            public sealed class AnyClassAnalyzer : DiagnosticAnalyzer
            {
                public const string DiagnosticId = "PLUGIN001";

                private static readonly DiagnosticDescriptor Rule = new(
                    DiagnosticId,
                    "Plugin saw a class declaration",
                    "Plugin analyzer saw class '{0}'",
                    "Plugin.Test",
                    DiagnosticSeverity.Info,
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
                    context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation(), declaration.Identifier.Text));
                }
            }
        }
        """;

    [Test]
    public async Task Analyze_WithProject_ConsoleFormat_ReportsAllDiagnosticSources()
    {
        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--project", FixtureProjectPath,
            "--history-dir", NewHistoryDir());

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        Assert.That(stdOut, Does.Contain("TP0001"), "empty-test Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("TP0002"), "Thread.Sleep Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("TP0003"), "non-descriptive-name Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("TP0004"), "shared-mutable-state Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("TP0005"), "duplicate-test Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("TP0006"), "async-void-test Roslyn analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("SLOW001"), "slow-test Application analyzer diagnostic missing");
        Assert.That(stdOut, Does.Contain("Runs Analyzed:     1"));
    }

    [Test]
    public async Task Analyze_WithDisabledAnalyzers_OmitsThoseRulesButKeepsOthers()
    {
        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--project", FixtureProjectPath,
            "--history-dir", NewHistoryDir(),
            "--disable-analyzers", "TP0001,TP0002");

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        Assert.That(stdOut, Does.Not.Contain("TP0001"), "TP0001 should have been disabled");
        Assert.That(stdOut, Does.Not.Contain("TP0002"), "TP0002 should have been disabled");
        Assert.That(stdOut, Does.Contain("TP0003"), "TP0003 should still run when not disabled");
    }

    [Test]
    public async Task Analyze_WithAnalyzerPlugin_IncludesPluginDiagnosticAlongsideBuiltIns()
    {
        var pluginDir = Path.Combine(Path.GetTempPath(), "testpilot-it-plugin", Guid.NewGuid().ToString());
        Directory.CreateDirectory(pluginDir);

        try
        {
            var pluginProjectPath = Path.Combine(pluginDir, "TestPlugin.csproj");
            await File.WriteAllTextAsync(pluginProjectPath, PluginProjectFileContents);
            await File.WriteAllTextAsync(Path.Combine(pluginDir, "AnyClassAnalyzer.cs"), PluginAnalyzerSource);

            var (buildExitCode, _, buildStdErr) = await CliProcess.RunDotnetAsync(null, "build", pluginProjectPath, "-c", "Release");
            Assert.That(buildExitCode, Is.EqualTo(0), $"plugin build failed: {buildStdErr}");

            var pluginDllPath = Path.Combine(pluginDir, "bin", "Release", "netstandard2.0", "TestPlugin.dll");
            Assert.That(File.Exists(pluginDllPath), Is.True, "plugin DLL was not produced");

            var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
                null,
                "analyze", _resultXmlPath,
                "--project", FixtureProjectPath,
                "--history-dir", NewHistoryDir(),
                "--analyzer-plugins", pluginDllPath);

            Assert.That(exitCode, Is.EqualTo(0), stdErr);
            Assert.That(stdOut, Does.Contain("PLUGIN001"), "plugin analyzer diagnostic missing");
            Assert.That(stdOut, Does.Contain("TP0001"), "built-in analyzer diagnostic missing alongside plugin");
        }
        finally
        {
            Directory.Delete(pluginDir, recursive: true);
        }
    }

    [Test]
    public async Task Analyze_WithNonexistentAnalyzerPlugin_ReturnsExitCode1WithErrorMessage()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"testpilot-missing-plugin-{Guid.NewGuid()}.dll");

        var (exitCode, _, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--project", FixtureProjectPath,
            "--history-dir", NewHistoryDir(),
            "--analyzer-plugins", missingPath);

        Assert.That(exitCode, Is.EqualTo(1));
        Assert.That(stdErr, Does.Contain("Analyzer plugin not found"));
    }

    [Test]
    public async Task Analyze_JsonFormat_ProducesValidJsonWithRuleIdsAndSourceLocations()
    {
        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--project", FixtureProjectPath,
            "--history-dir", NewHistoryDir(),
            "--format", "json");

        Assert.That(exitCode, Is.EqualTo(0), stdErr);

        using var document = JsonDocument.Parse(stdOut);
        var diagnostics = document.RootElement.GetProperty("diagnostics").EnumerateArray().ToList();
        var ruleIds = diagnostics.Select(d => d.GetProperty("ruleId").GetString()).ToList();

        Assert.That(ruleIds, Does.Contain("TP0001"));
        Assert.That(ruleIds, Does.Contain("TP0002"));

        var emptyTestDiagnostic = diagnostics.Single(d => d.GetProperty("ruleId").GetString() == "TP0001");
        Assert.That(emptyTestDiagnostic.GetProperty("location").GetProperty("filePath").GetString(), Does.EndWith("UnitTest1.cs"));
    }

    [Test]
    public async Task Analyze_WithoutProject_FallsBackToSyntheticSuiteWithNoRoslynDiagnostics()
    {
        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--history-dir", NewHistoryDir());

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        Assert.That(stdOut, Does.Contain("Runs Analyzed:     1"));
        Assert.That(stdOut, Does.Not.Contain("TP0001"));
        Assert.That(stdOut, Does.Not.Contain("TP0002"));
    }

    [Test]
    public async Task Analyze_UnknownFormat_ReturnsExitCode1WithErrorMessage()
    {
        var (exitCode, _, stdErr) = await CliProcess.RunAsync(
            null,
            "analyze", _resultXmlPath,
            "--history-dir", NewHistoryDir(),
            "--format", "yaml");

        Assert.That(exitCode, Is.EqualTo(1));
        Assert.That(stdErr, Does.Contain("Unknown report format"));
    }

    [Test]
    public async Task Analyze_UsesTestPilotJsonFormatDefault_WhenCliFlagOmitted()
    {
        var workingDirectory = Path.Combine(Path.GetTempPath(), "testpilot-it-cwd", Guid.NewGuid().ToString());
        Directory.CreateDirectory(workingDirectory);

        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(workingDirectory, "testpilot.json"),
                """{ "format": "markdown" }""");

            var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
                workingDirectory,
                "analyze", _resultXmlPath,
                "--history-dir", NewHistoryDir());

            Assert.That(exitCode, Is.EqualTo(0), stdErr);
            Assert.That(stdOut, Does.StartWith("# TestPilot.NET Analysis Report"));
        }
        finally
        {
            Directory.Delete(workingDirectory, recursive: true);
        }
    }

    [Test]
    public async Task Analyze_CliFlagOverridesTestPilotJson()
    {
        var workingDirectory = Path.Combine(Path.GetTempPath(), "testpilot-it-cwd", Guid.NewGuid().ToString());
        Directory.CreateDirectory(workingDirectory);

        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(workingDirectory, "testpilot.json"),
                """{ "format": "markdown" }""");

            var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
                workingDirectory,
                "analyze", _resultXmlPath,
                "--history-dir", NewHistoryDir(),
                "--format", "console");

            Assert.That(exitCode, Is.EqualTo(0), stdErr);
            Assert.That(stdOut, Does.StartWith("TestPilot.NET Analysis Report"));
        }
        finally
        {
            Directory.Delete(workingDirectory, recursive: true);
        }
    }
}
