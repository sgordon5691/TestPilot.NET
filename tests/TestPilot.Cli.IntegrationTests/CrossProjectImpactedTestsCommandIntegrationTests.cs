using LibGit2Sharp;

namespace TestPilot.Cli.IntegrationTests;

/// <summary>
/// End-to-end coverage for "testpilot impacted-tests" following a real ProjectReference: the
/// test project references a separate production class library project, and changing a file in
/// the production project should still surface as impact on the test that calls into it.
/// </summary>
public class CrossProjectImpactedTestsCommandIntegrationTests
{
    private string _repoPath = null!;
    private string _testsProjectPath = null!;
    private string _initialCommitSha = null!;

    private const string ProductionProjectFileContents = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net8.0</TargetFramework>
            <LangVersion>latest</LangVersion>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>

        </Project>
        """;

    private const string AddHelperSource = """
        namespace Production
        {
            public static class AddHelper
            {
                public static int Add(int a, int b) => a + b;
            }
        }
        """;

    private const string TestsProjectFileContents = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net8.0</TargetFramework>
            <LangVersion>latest</LangVersion>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <IsPackable>false</IsPackable>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
          </ItemGroup>

          <ItemGroup>
            <ProjectReference Include="..\Production\Production.csproj" />
          </ItemGroup>

        </Project>
        """;

    private const string CalculatorTestsSource = """
        using NUnit.Framework;

        namespace Tests
        {
            public class CalculatorTests
            {
                [Test]
                public void Add_ReturnsSum()
                {
                    Assert.That(Production.AddHelper.Add(2, 2), Is.EqualTo(4));
                }

                [Test]
                public void UnrelatedTest_DoesNotTouchProduction()
                {
                    Assert.That(1 + 1, Is.EqualTo(2));
                }
            }
        }
        """;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _repoPath = Path.Combine(Path.GetTempPath(), "testpilot-it-impact-crossproject", Guid.NewGuid().ToString());
        var productionDir = Path.Combine(_repoPath, "Production");
        var testsDir = Path.Combine(_repoPath, "Tests");
        Directory.CreateDirectory(productionDir);
        Directory.CreateDirectory(testsDir);

        _testsProjectPath = Path.Combine(testsDir, "Tests.csproj");

        await File.WriteAllTextAsync(Path.Combine(productionDir, "Production.csproj"), ProductionProjectFileContents);
        await File.WriteAllTextAsync(Path.Combine(productionDir, "AddHelper.cs"), AddHelperSource);
        await File.WriteAllTextAsync(_testsProjectPath, TestsProjectFileContents);
        await File.WriteAllTextAsync(Path.Combine(testsDir, "CalculatorTests.cs"), CalculatorTestsSource);

        Repository.Init(_repoPath);
        using (var repo = new Repository(_repoPath))
        {
            Commands.Stage(repo, "*");
            var signature = new Signature("Test", "test@example.com", DateTimeOffset.UtcNow);
            _initialCommitSha = repo.Commit("Initial", signature, signature).Sha;
        }

        var (restoreExitCode, _, restoreStdErr) = await CliProcess.RunDotnetAsync(null, "restore", _testsProjectPath);
        Assert.That(restoreExitCode, Is.EqualTo(0), $"restore failed: {restoreStdErr}");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (Directory.Exists(_repoPath))
        {
            foreach (var file in Directory.EnumerateFiles(_repoPath, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_repoPath, recursive: true);
        }
    }

    [SetUp]
    public void ResetWorkingTree()
    {
        using var repo = new Repository(_repoPath);
        Commands.Checkout(repo, _initialCommitSha, new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });
    }

    [Test]
    public async Task ImpactedTests_ProductionFileChanged_OnlyItsCallerIsReported()
    {
        var productionFile = Path.Combine(_repoPath, "Production", "AddHelper.cs");
        await File.WriteAllTextAsync(productionFile, AddHelperSource.Replace("a + b", "a + b + 0"));

        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "impacted-tests",
            "--since", _initialCommitSha,
            "--project", _testsProjectPath,
            "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        var impacted = stdOut.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.That(impacted, Is.EquivalentTo(new[] { "Tests.CalculatorTests.Add_ReturnsSum" }));
    }
}
