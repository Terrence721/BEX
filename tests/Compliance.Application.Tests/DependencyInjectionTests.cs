using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.Compliance.Application;

namespace BEX.Compliance.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddComplianceApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var result = services.AddComplianceApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var surveillanceService = sp.GetRequiredService<ISurveillanceService>();
        Assert.NotNull(surveillanceService);
    }
}
