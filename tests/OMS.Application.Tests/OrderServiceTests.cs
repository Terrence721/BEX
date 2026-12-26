// cspell:ignore EURUSD

using BEX.OMS.Application;
using BEX.OMS.Domain;

namespace BEX.OMS.Application.Tests;

public sealed class OrderServiceTests
{
    [Fact]
    public async Task SubmitOrder_NewOrder_ReturnsNewReport()
    {
        // Arrange
        var orders = new TestOrderRepository();
        var reports = new TestReportRepository();
        var publisher = new RecordingPublisher();
        var service = new OrderService(orders, reports, publisher);

        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 100_000m, CreatedAt: default);

        // Act
        var report = await service.SubmitOrderAsync(order, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("ord-1", report.OrderId);
        Assert.Equal(OrderStatus.New, report.Status);
        Assert.Equal(order.Qty, report.Qty);
        Assert.Equal(0m, report.CumQty);
        Assert.Single(reports.All);
        Assert.Single(orders.All);
        Assert.Single(publisher.Events);
    }

    [Fact]
    public async Task SubmitOrder_DuplicateOrderId_ReturnsExistingReport_WithoutRepublishing()
    {
        // Arrange
        var orders = new TestOrderRepository();
        var reports = new TestReportRepository();
        var publisher = new RecordingPublisher();
        var service = new OrderService(orders, reports, publisher);

        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 100_000m, CreatedAt: default);

        var first = await service.SubmitOrderAsync(order, TestContext.Current.CancellationToken);

        // Act - at-least-once delivery: the same order id arrives again.
        var second = await service.SubmitOrderAsync(order, TestContext.Current.CancellationToken);

        // Assert - the duplicate is idempotent: the exact same report instance is
        // returned and nothing is re-recorded or re-published downstream.
        Assert.Same(first, second);
        Assert.Single(orders.All);
        Assert.Single(reports.All);
        Assert.Single(publisher.Events);
    }

    [Fact]
    public async Task CancelOrder_TerminalStatus_Throws()
    {
        // Arrange
        var orders = new TestOrderRepository();
        var reports = new TestReportRepository();
        var service = new OrderService(orders, reports);
        var order = new Order("ord-1", "client-1", "EURUSD", OrderSide.Buy, 100_000m,
            Status: OrderStatus.Filled,
            CreatedAt: default);
        orders.Add(order);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CancelOrderAsync("ord-1", TestContext.Current.CancellationToken));
        Assert.Contains("terminal status", ex.Message);
    }

    private sealed class TestOrderRepository : IOrderRepository
    {
        private readonly Dictionary<string, Order> _orders = new(StringComparer.OrdinalIgnoreCase);

        public Order? GetById(string orderId) => _orders.GetValueOrDefault(orderId);
        public IEnumerable<Order> GetByClientId(string clientId) => _orders.Values.Where(o => o.ClientId == clientId);
        public IEnumerable<Order> GetByInstrumentId(string instrumentId) => _orders.Values.Where(o => o.InstrumentId == instrumentId);
        public IEnumerable<Order> GetByStatus(OrderStatus status) => _orders.Values.Where(o => o.Status == status);

        public void Add(Order order)
        {
            if (!_orders.TryAdd(order.OrderId, order))
            {
                throw new InvalidOperationException($"Order '{order.OrderId}' already exists.");
            }
        }

        public void Update(Order order)
        {
            if (!_orders.TryGetValue(order.OrderId, out _))
            {
                throw new InvalidOperationException($"Order '{order.OrderId}' not found.");
            }

            _orders[order.OrderId] = order;
        }

        public bool Remove(string orderId) => _orders.Remove(orderId);

        public IReadOnlyCollection<Order> All => _orders.Values;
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

    private sealed class RecordingPublisher : ITradeEventPublisher
    {
        public List<TradeEvent> Events { get; } = [];

        public void Publish(TradeEvent tradeEvent) => Events.Add(tradeEvent);
    }
}
