namespace BEX.Analytics.Application;

using BEX.Analytics.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddAnalyticsApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAnalyticsInfrastructure();
        services.AddScoped<ITcaService, TcaService>();
        return services;
    }
}
