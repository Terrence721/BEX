using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure;

namespace BEX.Analytics.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddAnalyticsApplication_RegistersTcaService()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TcaRecords:SeedCount"] = "2"
            })
            .Build();

        // Act
        var result = services.AddAnalyticsApplication(configuration);

        // Assert
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        // ITcaService should be resolvable as scoped
        var tcaService = sp.GetRequiredService<ITcaService>();
        Assert.NotNull(tcaService);

        // ITcaRepository should be the seeded InMemoryTcaRepository singleton
        var repo = sp.GetRequiredService<ITcaRepository>();
        Assert.NotNull(repo);

        // ITcaEventPublisher should be the seeded InMemoryTcaEventPublisher singleton
        var publisher = sp.GetRequiredService<ITcaEventPublisher>();
        Assert.NotNull(publisher);
    }

    [Fact]
    public void AddAnalyticsInfrastructure_RegistersSeedRepository()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        // Act
        var result = services.AddAnalyticsInfrastructure();

        // Assert
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        // Seeded singleton ITcaRepository
        var repo = sp.GetRequiredService<ITcaRepository>();
        Assert.NotNull(repo);
        var records = repo.GetAll();
        Assert.Equal(2, records.Count);
    }
}