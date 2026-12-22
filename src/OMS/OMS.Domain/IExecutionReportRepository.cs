namespace BEX.OMS.Domain;

/// <summary>
/// Repository for execution report persistence and retrieval.
/// </summary>
public interface IExecutionReportRepository
{
    /// <summary>
    /// Gets execution reports for an order.
    /// </summary>
    IEnumerable<ExecutionReport> GetByOrderId(string orderId);

    /// <summary>
    /// Gets the latest execution report for an order.
    /// </summary>
    ExecutionReport? GetLatestByOrderId(string orderId);

    /// <summary>
    /// Adds an execution report.
    /// </summary>
    void Add(ExecutionReport report);
}