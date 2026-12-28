using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application.Tests;

/// <summary>
/// Unit tests for <see cref="ExecutionService"/>: resolution of an execution
/// strategy for the (client, instrument class) pair and delegation of the order
/// to it.
/// </summary>
public sealed class ExecutionServiceTests
{
    // cspell:ignore FXSPOT
    private static Order Order(string orderId = "ord-1") =>
        new(orderId, "client-1", "FXSPOT", OrderSide.Buy, 100_000m);

    [Fact]
    public async Task Execute_ResolvesStrategyForClientAndClassAndDelegates()
    {
        // Arrange
        var strategy = new StubExecutionStrategy(
            new ExecutionPlan("ord-1", ExecutionStatus.Filled, 100_000m, 1.10m, null));
        var factory = new RecordingExecutionStrategyFactory(strategy);
        var service = new ExecutionService(factory);

        // Act
        var plan = await service.ExecuteAsync("client-1", "spot", Order(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1.10m, plan.ExecutedPrice);
        Assert.Equal("client-1", factory.ResolvedClientId);
        Assert.Equal("spot", factory.ResolvedInstrumentClass);
        Assert.Same(strategy, factory.ResolvedStrategy);
    }

    [Fact]
    public async Task Execute_RejectionFromStrategy_PropagatesInPlan()
    {
        // Arrange
        var strategy = new StubExecutionStrategy(
            new ExecutionPlan("ord-1", ExecutionStatus.Rejected, 0m, null, "insufficient margin"));
        var service = new ExecutionService(new RecordingExecutionStrategyFactory(strategy));

        // Act
        var plan = await service.ExecuteAsync("client-1", "spot", Order(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ExecutionStatus.Rejected, plan.Status);
        Assert.Equal("insufficient margin", plan.RejectionReason);
        Assert.Null(plan.ExecutedPrice);
    }

    [Fact]
    public async Task Execute_PartialFill_PropagatesInPlan()
    {
        // Arrange
        var strategy = new StubExecutionStrategy(
            new ExecutionPlan("ord-1", ExecutionStatus.PartiallyFilled, 50_000m, 1.11m, null));
        var service = new ExecutionService(new RecordingExecutionStrategyFactory(strategy));

        // Act
        var plan = await service.ExecuteAsync("client-1", "spot", Order(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ExecutionStatus.PartiallyFilled, plan.Status);
        Assert.Equal(50_000m, plan.ExecutedQty);
    }

    // ---- fakes ----

    private sealed class RecordingExecutionStrategyFactory : IExecutionStrategyFactory
    {
        private readonly IExecutionStrategy _strategy;

        public RecordingExecutionStrategyFactory(IExecutionStrategy strategy) => _strategy = strategy;

        public string? ResolvedClientId { get; private set; }
        public string? ResolvedInstrumentClass { get; private set; }
        public IExecutionStrategy ResolvedStrategy => _strategy;

        public IExecutionStrategy ResolveExecutionStrategy(string clientId, string instrumentClass)
        {
            ResolvedClientId = clientId;
            ResolvedInstrumentClass = instrumentClass;
            return _strategy;
        }
    }

    private sealed class StubExecutionStrategy : IExecutionStrategy
    {
        private readonly ExecutionPlan _plan;

        public StubExecutionStrategy(ExecutionPlan plan) => _plan = plan;

        public string StrategyId => "stub-exec";
        public string Version => "1";

        public ExecutionPlan Execute(Order order) => _plan with { OrderId = order.OrderId };
    }
}
