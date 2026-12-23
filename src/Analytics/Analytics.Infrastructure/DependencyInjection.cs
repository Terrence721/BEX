namespace BEX.Analytics.Infrastructure;

using BEX.Analytics.Domain;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddAnalyticsInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<ITcaRepository, InMemoryTcaRepository>();
        return services;
    }
}
