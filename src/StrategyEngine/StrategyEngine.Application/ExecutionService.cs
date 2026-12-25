using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Implementation of order execution using the capability-split execution strategy factory.
/// </summary>
public sealed class ExecutionService : IExecutionService
{
    private readonly IExecutionStrategyFactory _executionStrategyFactory;

    public ExecutionService(IExecutionStrategyFactory executionStrategyFactory)
    {
        _executionStrategyFactory = executionStrategyFactory;
    }

    public Task<ExecutionPlan> ExecuteAsync(string clientId, string instrumentClass, Order order, CancellationToken cancellationToken = default)
    {
        var strategy = _executionStrategyFactory.ResolveExecutionStrategy(clientId, instrumentClass);
        var plan = strategy.Execute(order);
        return Task.FromResult(plan);
    }
}