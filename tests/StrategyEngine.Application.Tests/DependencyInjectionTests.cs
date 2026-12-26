using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.StrategyEngine.Application;
using BEX.StrategyEngine.Application.Tests.InMemory;

namespace BEX.StrategyEngine.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddStrategyEngineApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BexSql"] = "Data Source=fake;Database=fake"
            })
            .Build();

        var result = services.AddStrategyEngineApplication(configuration);
        Assert.NotNull(result);

        // The Application layer leaves its strategy-factory / market-data dependencies
        // to the host (StrategyEngine.Api registers them); the bridge mirrors that
        // host registration for the test-side provider.
        services.AddStrategyEngineHostServices();

        var sp = services.BuildServiceProvider();

        var marketDataService = sp.GetRequiredService<IMarketDataService>();
        Assert.NotNull(marketDataService);
        var quotingService = sp.GetRequiredService<IQuotingService>();
        Assert.NotNull(quotingService);
        var executionService = sp.GetRequiredService<IExecutionService>();
        Assert.NotNull(executionService);
    }

    [Fact]
    public void AddStrategyEngineApplication_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddStrategyEngineApplication(configuration));
        Assert.Contains("BexSql", exception.Message);
    }
}
