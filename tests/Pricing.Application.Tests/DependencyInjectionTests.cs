using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Pricing.Application;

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
    public void AddPricingApplication_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddPricingApplication(configuration));
        Assert.Contains("BexSql", exception.Message);
    }
}
