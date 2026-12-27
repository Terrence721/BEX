using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Pricing.Application;
using BEX.Pricing.Domain;

namespace BEX.Pricing.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddPricingApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BexSql"] = "Data Source=fake;Database=fake"
            })
            .Build();

        var result = services.AddPricingApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var pricingService = sp.GetRequiredService<IPricingService>();
        Assert.NotNull(pricingService);
    }

    [Fact]
    public void AddPricingApplication_RegistersFxRateServiceAndProvider()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BexSql"] = "Data Source=fake;Database=fake"
            })
            .Build();

        // The Frankfurter provider resolves its ILogger from the container.
        services.AddLogging();

        services.AddPricingApplication(configuration);
        var sp = services.BuildServiceProvider();

        // The application service is scoped; the provider is a singleton.
        using var scope = sp.CreateScope();
        var fxRateService = scope.ServiceProvider.GetRequiredService<IFxRateService>();
        Assert.NotNull(fxRateService);

        var provider = sp.GetRequiredService<IFxRateProvider>();
        Assert.NotNull(provider);
    }

    [Fact]
    public void AddPricingApplication_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddPricingApplication(configuration));
        Assert.Contains("BexSql", exception.Message);
    }
}
