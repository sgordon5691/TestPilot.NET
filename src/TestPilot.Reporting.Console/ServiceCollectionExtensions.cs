using Microsoft.Extensions.DependencyInjection;
using TestPilot.Abstractions;

namespace TestPilot.Reporting.Console;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTestPilotConsoleReporting(this IServiceCollection services)
    {
        return services.AddSingleton<IReportGenerator, ConsoleReportGenerator>();
    }
}
