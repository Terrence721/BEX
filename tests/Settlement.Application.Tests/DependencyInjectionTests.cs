using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Settlement.Application;

namespace BEX.Settlement.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddSettlementApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var result = services.AddSettlementApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var settlementService = sp.GetRequiredService<ISettlementService>();
        Assert.NotNull(settlementService);
    }
}
