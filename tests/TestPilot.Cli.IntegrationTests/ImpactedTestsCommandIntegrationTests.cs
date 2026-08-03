using LibGit2Sharp;

namespace TestPilot.Cli.IntegrationTests;

/// <summary>
/// End-to-end coverage for "testpilot impacted-tests": builds a small two-helper-file NUnit
/// project in a throwaway git repo, restores it once, then per test modifies exactly one
/// helper file and verifies only the test that calls into it is reported as impacted.
/// </summary>
public class ImpactedTestsCommandIntegrationTests
{
    private string _repoPath = null!;
    private string _projectPath = null!;
    private string _initialCommitSha = null!;

    private const string AddHelperSource = """
        namespace SampleImpact
        {
            public static class AddHelper
            {
                public static int Add(int a, int b) => a + b;
            }
        }
        """;

    private const string SubtractHelperSource = """
        namespace SampleImpact
        {
            public static class SubtractHelper
            {
                public static int Subtract(int a, int b) => a - b;
            }
        }
        """;

    private const string CalculatorTestsSource = """
        using NUnit.Framework;

        namespace SampleImpact
        {
            public class CalculatorTests
            {
                [Test]
                public void Add_ReturnsSum()
                {
                    Assert.That(AddHelper.Add(2, 2), Is.EqualTo(4));
                }

                [Test]
                public void Subtract_ReturnsDifference()
                {
                    Assert.That(SubtractHelper.Subtract(5, 3), Is.EqualTo(2));
                }
            }
        }
        """;

    private const string ProjectFileContents = """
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

        </Project>
        """;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _repoPath = Path.Combine(Path.GetTempPath(), "testpilot-it-impact", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_repoPath);

        _projectPath = Path.Combine(_repoPath, "SampleImpact.csproj");
        await File.WriteAllTextAsync(_projectPath, ProjectFileContents);
        await File.WriteAllTextAsync(Path.Combine(_repoPath, "AddHelper.cs"), AddHelperSource);
        await File.WriteAllTextAsync(Path.Combine(_repoPath, "SubtractHelper.cs"), SubtractHelperSource);
        await File.WriteAllTextAsync(Path.Combine(_repoPath, "CalculatorTests.cs"), CalculatorTestsSource);

        Repository.Init(_repoPath);
        using (var repo = new Repository(_repoPath))
        {
            Commands.Stage(repo, "*");
            var signature = new Signature("Test", "test@example.com", DateTimeOffset.UtcNow);
            _initialCommitSha = repo.Commit("Initial", signature, signature).Sha;
        }

        var (restoreExitCode, _, restoreStdErr) = await CliProcess.RunDotnetAsync(null, "restore", _projectPath);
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
    public async Task ImpactedTests_HelperFileChanged_OnlyItsCallerIsReported()
    {
        await File.WriteAllTextAsync(
            Path.Combine(_repoPath, "AddHelper.cs"),
            AddHelperSource.Replace("a + b", "a + b + 0"));

        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "impacted-tests",
            "--since", _initialCommitSha,
            "--project", _projectPath,
            "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        var impacted = stdOut.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.That(impacted, Is.EquivalentTo(new[] { "SampleImpact.CalculatorTests.Add_ReturnsSum" }));
    }

    [Test]
    public async Task ImpactedTests_NoChanges_ReportsNoImpactedTests()
    {
        var (exitCode, stdOut, stdErr) = await CliProcess.RunAsync(
            null,
            "impacted-tests",
            "--since", _initialCommitSha,
            "--project", _projectPath,
            "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(0), stdErr);
        Assert.That(stdOut, Is.Empty);
    }

    [Test]
    public async Task ImpactedTests_UnknownRef_ReturnsExitCode1()
    {
        var (exitCode, _, stdErr) = await CliProcess.RunAsync(
            null,
            "impacted-tests",
            "--since", "not-a-real-ref",
            "--project", _projectPath,
            "--repo", _repoPath);

        Assert.That(exitCode, Is.EqualTo(1));
        Assert.That(stdErr, Does.Contain("Unknown git ref"));
    }
}
