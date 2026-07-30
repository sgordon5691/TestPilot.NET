using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.Application;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotApplication(this IServiceCollection services)
    {
        return services
            .AddSingleton<IAnalyzer, FlakyTestAnalyzer>()
            .AddSingleton<IAnalyzer, SlowTestAnalyzer>()
            .AddSingleton<AnalysisPipeline>();
    }
}
