using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Application service for execution report operations.
/// </summary>
public interface IExecutionReportService
{
    /// <summary>
    /// Gets the execution report history for an order.
    /// </summary>
    Task<IEnumerable<ExecutionReport>> GetExecutionReportsAsync(string orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the latest execution report for an order.
    /// </summary>
    Task<ExecutionReport?> GetLatestExecutionReportAsync(string orderId, CancellationToken cancellationToken = default);
}