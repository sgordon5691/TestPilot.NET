using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.XUnit;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotXUnit(this IServiceCollection services)
    {
        return services.AddSingleton<ITestFrameworkAdapter, XUnitTestFrameworkAdapter>();
    }
}
