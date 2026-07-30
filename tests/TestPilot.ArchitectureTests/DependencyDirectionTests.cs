using System.Reflection;
using NetArchTest.Rules;
using TestPilot.Abstractions;
using TestPilot.Domain;

namespace TestPilot.ArchitectureTests;

public class DependencyDirectionTests
{
    private static readonly string[] OuterLayerNamespaces =
    [
        "TestPilot.Infrastructure",
        "TestPilot.NUnit",
        "TestPilot.XUnit",
        "TestPilot.MSTest",
        "TestPilot.Trx",
        "TestPilot.Analyzers",
        "TestPilot.Analyzers.BUnit",
        "TestPilot.Analyzers.Playwright",
        "TestPilot.Reporting",
        "TestPilot.Cli",
    ];

    [Test]
    public void Domain_ShouldNotDependOnAnyOuterLayer()
    {
        var result = Types.InAssembly(typeof(TestSuite).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(OuterLayerNamespaces)
            .GetResult();

        Assert.That(result.IsSuccessful, Is.True, DescribeFailures(result));
    }

    [Test]
    public void Application_ShouldNotDependOnAnyOuterLayer()
    {
        var result = Types.InAssembly(Assembly.Load("TestPilot.Application"))
            .ShouldNot()
            .HaveDependencyOnAny(OuterLayerNamespaces)
            .GetResult();

        Assert.That(result.IsSuccessful, Is.True, DescribeFailures(result));
    }

    [Test]
    public void Abstractions_ShouldNotDependOnAnyOuterLayer()
    {
        var result = Types.InAssembly(typeof(IAnalyzer).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(OuterLayerNamespaces)
            .GetResult();

        Assert.That(result.IsSuccessful, Is.True, DescribeFailures(result));
    }

    private static string DescribeFailures(TestResult result)
    {
        if (result.FailingTypes is null)
        {
            return string.Empty;
        }

        var offenders = result.FailingTypes.Select(t => t.FullName);
        return $"Types violating dependency direction: {string.Join(", ", offenders)}";
    }
}
