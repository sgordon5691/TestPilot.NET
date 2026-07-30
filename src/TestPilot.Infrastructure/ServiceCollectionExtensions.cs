using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotInfrastructure(this IServiceCollection services)
    {
        return services.AddSingleton<IHistoryStore, JsonLinesHistoryStore>();
    }
}
