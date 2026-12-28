using BEX.OMS.Application;
using BEX.OMS.Domain;

// cspell:ignore EURUSD

namespace BEX.OMS.Application.Tests;

/// <summary>
/// Unit tests for <see cref="ExecutionReportService"/>: retrieval of execution
/// reports by order and the latest report for an order, delegating to the
/// execution report repository.
/// </summary>
public sealed class ExecutionReportServiceTests
{
    private static ExecutionReport ReportFor(string orderId, string execId, decimal cumQty, OrderStatus status)
    {
        return new ExecutionReport(
            orderId,
            "client-1",
            "EURUSD",
            OrderSide.Buy,
            OrderType.Market,
            TimeInForce.Day,
            100_000m,
            null,
            status,
            0m,
            cumQty,
            1.10m,
            1.10m,
            100m,
            execId,
            null,
            DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task GetExecutionReports_ReturnsAllReportsForOrder()
    {
        // Arrange
        var repo = new TestReportRepository();
        repo.Add(ReportFor("ord-1", "ex-1", 50_000m, OrderStatus.PartiallyFilled));
        repo.Add(ReportFor("ord-1", "ex-2", 100_000m, OrderStatus.Filled));
        repo.Add(ReportFor("ord-2", "ex-3", 1_000m, OrderStatus.Filled));
        var service = new ExecutionReportService(repo);

        // Act
        var reports = (await service.GetExecutionReportsAsync("ord-1", TestContext.Current.CancellationToken)).ToList();

        // Assert
        Assert.Equal(2, reports.Count);
        Assert.All(reports, r => Assert.Equal("ord-1", r.OrderId));
        Assert.Contains(reports, r => r.ExecutionId == "ex-1");
        Assert.Contains(reports, r => r.ExecutionId == "ex-2");
    }

    [Fact]
    public async Task GetExecutionReports_UnknownOrder_ReturnsNone()
    {
        // Arrange
        var repo = new TestReportRepository();
        var service = new ExecutionReportService(repo);

        // Act
        var reports = await service.GetExecutionReportsAsync("missing", TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(reports);
    }

    [Fact]
    public async Task GetLatestExecutionReport_ReturnsLastReportForOrder()
    {
        // Arrange
        var repo = new TestReportRepository();
        repo.Add(ReportFor("ord-1", "ex-1", 50_000m, OrderStatus.PartiallyFilled));
        repo.Add(ReportFor("ord-1", "ex-2", 100_000m, OrderStatus.Filled));
        var service = new ExecutionReportService(repo);

        // Act
        var latest = await service.GetLatestExecutionReportAsync("ord-1", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(latest);
        Assert.Equal("ex-2", latest!.ExecutionId);
        Assert.Equal(OrderStatus.Filled, latest.Status);
    }

    [Fact]
    public async Task GetLatestExecutionReport_UnknownOrder_ReturnsNull()
    {
        // Arrange
        var service = new ExecutionReportService(new TestReportRepository());

        // Act
        var latest = await service.GetLatestExecutionReportAsync("missing", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(latest);
    }

    private sealed class TestReportRepository : IExecutionReportRepository
    {
        private readonly List<ExecutionReport> _reports = [];

        public IEnumerable<ExecutionReport> GetByOrderId(string orderId) =>
            _reports.Where(r => string.Equals(r.OrderId, orderId, StringComparison.OrdinalIgnoreCase));

        public ExecutionReport? GetLatestByOrderId(string orderId) =>
            _reports.LastOrDefault(r => string.Equals(r.OrderId, orderId, StringComparison.OrdinalIgnoreCase));

        public void Add(ExecutionReport report) => _reports.Add(report);

        public IReadOnlyCollection<ExecutionReport> All => _reports;
    }
}
