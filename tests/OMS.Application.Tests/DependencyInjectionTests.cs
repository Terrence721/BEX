using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.OMS.Application;
using BEX.OMS.Domain;

namespace BEX.OMS.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddOmsApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BexSql"] = "Data Source=fake;Database=fake"
            })
            .Build();

        var result = services.AddOmsApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var orderService = sp.GetRequiredService<IOrderService>();
        Assert.NotNull(orderService);
        var executionReportService = sp.GetRequiredService<IExecutionReportService>();
        Assert.NotNull(executionReportService);
        var clientService = sp.GetRequiredService<IClientService>();
        Assert.NotNull(clientService);
        var fixApplicationService = sp.GetRequiredService<IFixApplicationService>();
        Assert.NotNull(fixApplicationService);
        var fixMessageRepository = sp.GetRequiredService<IFixMessageRepository>();
        Assert.NotNull(fixMessageRepository);
    }

    [Fact]
    public void AddOmsApplication_WithoutConnectionString_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddOmsApplication(configuration));
        Assert.Contains("BexSql", exception.Message);
    }
}
