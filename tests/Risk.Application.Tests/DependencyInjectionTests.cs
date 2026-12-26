using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Risk.Application;

namespace BEX.Risk.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddRiskApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BexSql"] = "Data Source=fake;Database=fake"
            })
            .Build();

        var result = services.AddRiskApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var riskService = sp.GetRequiredService<IRiskService>();
        Assert.NotNull(riskService);
    }

    [Fact]
    public void AddRiskApplication_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddRiskApplication(configuration));
        Assert.Contains("BexSql", exception.Message);
    }
}
