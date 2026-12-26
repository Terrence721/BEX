using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BEX.ReferenceData.Application;

namespace BEX.ReferenceData.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddReferenceDataApplication_RegistersServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        var result = services.AddReferenceDataApplication(configuration);
        Assert.NotNull(result);

        var sp = services.BuildServiceProvider();

        var referenceDataService = sp.GetRequiredService<IReferenceDataService>();
        Assert.NotNull(referenceDataService);
    }
}
