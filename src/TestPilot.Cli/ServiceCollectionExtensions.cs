using Microsoft.Extensions.DependencyInjection;

namespace TestPilot.Cli;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotCli(this IServiceCollection services)
    {
        return services;
    }
}
