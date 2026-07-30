using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.Reporting.Json;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotJsonReporting(this IServiceCollection services)
    {
        return services.AddSingleton<IReportGenerator, JsonReportGenerator>();
    }
}
