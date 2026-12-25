using BEX.OMS.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory implementation of IExecutionReportRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemoryExecutionReportRepository : IExecutionReportRepository
{
    private readonly List<ExecutionReport> _reports = new();

    public IEnumerable<ExecutionReport> GetByOrderId(string orderId) =>
        _reports.Where(r => string.Equals(r.OrderId, orderId, StringComparison.OrdinalIgnoreCase));

    public ExecutionReport? GetLatestByOrderId(string orderId) =>
        _reports.LastOrDefault(r => string.Equals(r.OrderId, orderId, StringComparison.OrdinalIgnoreCase));

    public void Add(ExecutionReport report) =>
        _reports.Add(report);
}
