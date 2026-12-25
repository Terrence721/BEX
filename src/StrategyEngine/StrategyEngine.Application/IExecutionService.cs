using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Application;

/// <summary>
/// Application service for execution operations.
/// </summary>
public interface IExecutionService
{
    /// <summary>
    /// Executes an order using the client's configured execution strategy.
    /// </summary>
    Task<ExecutionPlan> ExecuteAsync(string clientId, string instrumentClass, Order order, CancellationToken cancellationToken = default);
}