using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.NUnit;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotNUnit(this IServiceCollection services)
    {
        return services.AddSingleton<ITestFrameworkAdapter, NUnitTestFrameworkAdapter>();
    }
}
