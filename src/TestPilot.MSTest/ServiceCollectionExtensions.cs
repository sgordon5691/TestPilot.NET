using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.MSTest;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotMSTest(this IServiceCollection services)
    {
        return services.AddSingleton<ITestFrameworkAdapter, MSTestTestFrameworkAdapter>();
    }
}
