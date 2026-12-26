using BEX.StrategyEngine.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace BEX.StrategyEngine.Application.Tests.InMemory;

/// <summary>
/// Test-side bridge for the host-supplied StrategyEngine dependencies:
/// <see cref="IMarketDataReactive"/>, the strategy registries and the
/// capability-split factories. The production <c>StrategyEngine.Application</c>
/// layer deliberately leaves these to the host (<c>StrategyEngine.Api/Program.cs</c>
/// registers them); this bridge mirrors those registrations in test code so a
/// DI test of <c>AddStrategyEngineApplication</c> can build a provider — the
/// same test-side-bridge pattern as
/// <c>BEX.Integration.Tests/InMemory/StrategyEngineOmsRiskBridge</c>.
/// </summary>
public static class StrategyEngineHostServiceBridge
{
    /// <summary>
    /// Registers the host-side StrategyEngine dependencies into the collection,
    /// mirroring <c>StrategyEngine.Api/Program.cs</c> (in-memory price feed,
    /// empty strategy registries — no strategy assignment is seeded here, so
    /// the DI test asserts resolvable registrations, not behavior).
    /// </summary>
    public static IServiceCollection AddStrategyEngineHostServices(this IServiceCollection services)
    {
        var priceProvider = new InMemoryLatestPriceProvider();
        services.AddSingleton<IMarketDataReactive>(priceProvider);
        services.AddSingleton<ILatestPriceProvider>(priceProvider);
        services.AddSingleton<IReadOnlyDictionary<string, Func<IQuotingStrategy>>>(_ =>
            new Dictionary<string, Func<IQuotingStrategy>>());
        services.AddSingleton<IReadOnlyDictionary<string, Func<IExecutionStrategy>>>(_ =>
            new Dictionary<string, Func<IExecutionStrategy>>());
        services.AddSingleton<IQuotingStrategyFactory, QuotingStrategyFactory>();
        services.AddSingleton<IExecutionStrategyFactory, ExecutionStrategyFactory>();

        return services;
    }
}
