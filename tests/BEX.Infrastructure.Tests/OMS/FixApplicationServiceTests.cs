using BEX.OMS.Application;
using BEX.OMS.Domain;

// cspell:ignore EURUSD

namespace BEX.OMS.Infrastructure.Tests;

/// <summary>
/// Tests for <see cref="FixApplicationService"/>, the FIX gateway translation layer that
/// turns inbound FIX messages into OMS orders and writes ExecutionReports back out.
/// Collaborators are in-memory fakes (the repo's convention — no mocking library), so the
/// suite is hermetic: no FIX socket, no database, no network.
/// </summary>
public sealed class FixApplicationServiceTests
{
    [Fact]
    public async Task ProcessOrderSingleAsync_ValidMessage_ReturnsOrderBuiltFromTheFixFields()
    {
        // Arrange
        var (service, _, messages) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1");

        // Act
        var order = await service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken);

        // Assert - the ClOrdId becomes the OMS order id, FIX fields carry across
        Assert.Equal("ord-1", order.OrderId);
        Assert.Equal("client-a", order.ClientId);
        Assert.Equal("EURUSD", order.InstrumentId);
        Assert.Equal(OrderSide.Buy, order.Side);
        Assert.Equal(100_000m, order.Qty);
        Assert.Equal(OrderType.Market, order.Type);
        Assert.Equal(TimeInForce.Day, order.TimeInForce);
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.True((DateTimeOffset.UtcNow - order.CreatedAt).Duration() < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_ValidMessage_SavesInboundMessageThenExecutionReport()
    {
        // Arrange
        var (service, _, messages) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1");

        // Act
        await service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken);

        // Assert - two writes: the inbound NewOrderSingle verbatim, then its ExecutionReport
        Assert.Equal(2, messages.All.Count);
        Assert.Same(message, messages.All[0]);

        var report = messages.All[1];
        Assert.Equal(FixMessageType.ExecutionReport, report.Type);
        Assert.Equal("ord-1", report.ClOrdId);
        Assert.Equal("client-a", report.ClientId);
        Assert.Equal(OrderStatus.New, report.Status);
        Assert.Equal(OrderStatus.New, report.ExecType);          // tag 150 mirrors tag 39
        Assert.Equal(100_000m, report.LeavesQty);
        Assert.NotNull(report.TransactTime);
        Assert.NotNull(report.SendingTime);
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_LimitOrder_CarriesPriceTypeAndTimeInForce()
    {
        // Arrange
        var (service, orders, _) = CreateService();
        var message = OrderSingle(clOrdId: "ord-limit") with
        {
            OrderType = OrderType.Limit,
            LimitPrice = 1.2345m,
            TimeInForce = TimeInForce.GTC,
        };

        // Act
        var order = await service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(OrderType.Limit, order.Type);
        Assert.Equal(1.2345m, order.LimitPrice);
        Assert.Equal(TimeInForce.GTC, order.TimeInForce);
        Assert.Equal(order, orders.GetById("ord-limit"));        // the order really landed in the repository
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_MissingClOrdId_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var message = OrderSingle(clOrdId: null);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken));
        Assert.Contains("ClOrdId is required.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_MissingInstrumentId_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1") with { InstrumentId = " " };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken));
        Assert.Contains("InstrumentId is required.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_MissingClientId_Throws()
    {
        // Arrange - SenderCompID (tag 49) is what attributes the order to a client
        var (service, _, messages) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1") with { ClientId = null };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken));
        Assert.Contains("ClientId (SenderCompID) is required.", ex.Message);
        Assert.Empty(messages.All);                              // rejected before anything was persisted
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_NonPositiveQty_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1") with { Qty = -5m };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken));
        Assert.Contains("Qty must be greater than zero.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderSingleAsync_MissingSide_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var message = OrderSingle(clOrdId: "ord-1") with { Side = null };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderSingleAsync(message, TestContext.Current.CancellationToken));
        Assert.Contains("Side is required.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderCancelReplaceAsync_UpdatesQtyAndLimit_AndReportsTheOriginalId()
    {
        // Arrange
        var (service, _, messages) = CreateService();
        await service.ProcessOrderSingleAsync(OrderSingle(clOrdId: "ord-1"), TestContext.Current.CancellationToken);

        var replace = new FixMessage
        {
            Type = FixMessageType.OrderCancelReplace,
            ClOrdId = "ord-1-repl",
            RefClOrdId = "ord-1",
            ClientId = "client-a",
            InstrumentId = "EURUSD",
            Side = OrderSide.Buy,
            Qty = 250_000m,
            LimitPrice = 1.25m,
        };

        // Act
        var order = await service.ProcessOrderCancelReplaceAsync(replace, TestContext.Current.CancellationToken);

        // Assert - the original order id is what gets replaced and reported
        Assert.Equal("ord-1", order.OrderId);
        Assert.Equal(250_000m, order.Qty);
        Assert.Equal(1.25m, order.LimitPrice);

        // The outbound report is keyed on the ORIGINAL order id: ToFixExecutionReport takes
        // ClOrdId from the ExecutionReport's OrderId and puts the request's RefClOrdId in tag 58.
        // The replace's own ClOrdId (tag 11) is not carried out, and tag 47 is left unset.
        var report = messages.All.Single(m => m.Type == FixMessageType.ExecutionReport && m.RefClOrdId == "ord-1");
        Assert.Equal("ord-1", report.ClOrdId);
        Assert.Equal("ord-1", report.RefClOrdId);
        Assert.Null(report.OrderOrigClOrdId);
        Assert.Equal(250_000m, report.Qty);
        Assert.Equal(1.25m, report.LimitPrice);
        Assert.Equal(OrderStatus.PendingReplace, report.Status);
        Assert.Equal(report.Status, report.ExecType);             // tag 150 mirrors tag 39
    }

    [Fact]
    public async Task ProcessOrderCancelReplaceAsync_OmittedQtyAndLimit_KeepTheOriginalValues()
    {
        // Arrange
        var (service, _, _) = CreateService();
        await service.ProcessOrderSingleAsync(OrderSingle(clOrdId: "ord-1"), TestContext.Current.CancellationToken);

        var replace = new FixMessage
        {
            Type = FixMessageType.OrderCancelReplace,
            ClOrdId = "ord-1-repl",
            RefClOrdId = "ord-1",
            ClientId = "client-a",
        };

        // Act
        var order = await service.ProcessOrderCancelReplaceAsync(replace, TestContext.Current.CancellationToken);

        // Assert - message.Qty ?? original.Qty semantics
        Assert.Equal(100_000m, order.Qty);
        Assert.Null(order.LimitPrice);
    }

    [Fact]
    public async Task ProcessOrderCancelReplaceAsync_MissingRefClOrdId_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var replace = new FixMessage
        {
            Type = FixMessageType.OrderCancelReplace,
            RefClOrdId = null,
            ClientId = "client-a",
            InstrumentId = "EURUSD",
            Side = OrderSide.Buy,
            Qty = 100_000m,
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderCancelReplaceAsync(replace, TestContext.Current.CancellationToken));
        Assert.Contains("RefClOrdId is required for cancel/replace.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderCancelReplaceAsync_UnknownOriginalOrder_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var replace = new FixMessage
        {
            Type = FixMessageType.OrderCancelReplace,
            RefClOrdId = "no-such-order",
            ClientId = "client-a",
            Qty = 100_000m,
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderCancelReplaceAsync(replace, TestContext.Current.CancellationToken));
        Assert.Contains("Original order 'no-such-order' not found.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderCancelAsync_CancelsTheOrderAndReportsIt()
    {
        // Arrange
        var (service, orders, messages) = CreateService();
        await service.ProcessOrderSingleAsync(OrderSingle(clOrdId: "ord-1"), TestContext.Current.CancellationToken);

        var cancel = new FixMessage
        {
            Type = FixMessageType.OrderCancel,
            RefClOrdId = "ord-1",
            ClientId = "client-a",
        };

        // Act
        var order = await service.ProcessOrderCancelAsync(cancel, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("ord-1", order.OrderId);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(OrderStatus.Cancelled, orders.GetById("ord-1")!.Status);

        var report = messages.All.Single(m => m.Type == FixMessageType.ExecutionReport && m.RefClOrdId == "ord-1");
        Assert.Equal(OrderStatus.Cancelled, report.Status);
        Assert.Equal(OrderStatus.Cancelled, report.ExecType);
        Assert.Equal(0m, report.LeavesQty);
    }

    [Fact]
    public async Task ProcessOrderCancelAsync_MissingRefClOrdId_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var cancel = new FixMessage
        {
            Type = FixMessageType.OrderCancel,
            RefClOrdId = null,
            ClientId = "client-a",
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderCancelAsync(cancel, TestContext.Current.CancellationToken));
        Assert.Contains("RefClOrdId is required for cancel.", ex.Message);
    }

    [Fact]
    public async Task ProcessOrderCancelAsync_UnknownOriginalOrder_Throws()
    {
        // Arrange
        var (service, _, _) = CreateService();
        var cancel = new FixMessage
        {
            Type = FixMessageType.OrderCancel,
            RefClOrdId = "no-such-order",
            ClientId = "client-a",
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ProcessOrderCancelAsync(cancel, TestContext.Current.CancellationToken));
        Assert.Contains("Original order 'no-such-order' not found.", ex.Message);
    }

    [Fact]
    public async Task SendExecutionReportAsync_PersistsAndReturnsTheSameMessage()
    {
        // Arrange
        var (service, _, messages) = CreateService();
        var report = new FixMessage
        {
            Type = FixMessageType.ExecutionReport,
            ClOrdId = "ord-1",
            ClientId = "client-a",
            InstrumentId = "EURUSD",
            Side = OrderSide.Buy,
            Qty = 100_000m,
            Status = OrderStatus.Filled,
            ExecType = OrderStatus.Filled,
            LeavesQty = 0m,
            AvgPrice = 1.2340m,
            TransactTime = DateTimeOffset.UtcNow.ToString("O"),
        };

        // Act
        var result = await service.SendExecutionReportAsync(report);

        // Assert - the report is written out and handed back unchanged
        Assert.Same(report, result);
        Assert.Single(messages.All);
        Assert.Same(report, messages.All[0]);
        Assert.Equal(1.2340m, messages.All[0].AvgPrice);
    }

    [Fact]
    public async Task ConnectAsyncAndDisconnectAsync_TrackSessionState()
    {
        // Arrange
        var (service, _, _) = CreateService();
        Assert.False(service.SessionState.IsConnected);

        // Act
        await service.ConnectAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(service.SessionState.IsConnected);
        Assert.NotNull(service.SessionState.LastHeartbeat);

        // Act
        await service.DisconnectAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.False(service.SessionState.IsConnected);
        Assert.NotNull(service.SessionState.LastHeartbeat);
    }

    private static (FixApplicationService Service, TestOrderRepository Orders, TestFixMessageRepository Messages) CreateService()
    {
        var orders = new TestOrderRepository();
        var messages = new TestFixMessageRepository();
        var service = new FixApplicationService(new TestOrderService(orders), messages);
        return (service, orders, messages);
    }

    private static FixMessage OrderSingle(string? clOrdId) => new()
    {
        Type = FixMessageType.OrderSingle,
        ClOrdId = clOrdId,
        ClientId = "client-a",
        InstrumentId = "EURUSD",
        Side = OrderSide.Buy,
        Qty = 100_000m,
        OrderType = OrderType.Market,
        TimeInForce = TimeInForce.Day,
    };

    private sealed class TestOrderRepository : IOrderRepository
    {
        private readonly Dictionary<string, Order> _orders = new(StringComparer.OrdinalIgnoreCase);

        public Order? GetById(string orderId) => _orders.GetValueOrDefault(orderId);
        public IEnumerable<Order> GetByClientId(string clientId) => _orders.Values.Where(o => o.ClientId == clientId);
        public IEnumerable<Order> GetByInstrumentId(string instrumentId) => _orders.Values.Where(o => o.InstrumentId == instrumentId);
        public IEnumerable<Order> GetByStatus(OrderStatus status) => _orders.Values.Where(o => o.Status == status);
        public void Add(Order order) => _orders.TryAdd(order.OrderId, order);
        public void Update(Order order) => _orders[order.OrderId] = order;
        public bool Remove(string orderId) => _orders.Remove(orderId);
        public IReadOnlyCollection<Order> All => _orders.Values;
    }

    /// <summary>In-memory stand-in for OMS order handling: stores the order and echoes an ExecutionReport.</summary>
    private sealed class TestOrderService : IOrderService
    {
        private readonly TestOrderRepository _orders;

        public TestOrderService(TestOrderRepository orders) => _orders = orders;

        public Task<ExecutionReport> SubmitOrderAsync(Order order, CancellationToken cancellationToken = default)
        {
            _orders.Add(order);
            return Task.FromResult(Report(order, order.Status, LeavesQty: order.Qty, CumQty: 0m, AvgPx: null, RejectReason: null));
        }

        public Task<ExecutionReport> CancelOrderAsync(string orderId, CancellationToken cancellationToken = default)
        {
            var order = Require(orderId) with { Status = OrderStatus.Cancelled };
            _orders.Update(order);
            return Task.FromResult(Report(order, OrderStatus.Cancelled, LeavesQty: 0m, CumQty: order.Qty, AvgPx: null, RejectReason: "Cancelled"));
        }

        public Task<ExecutionReport> ReplaceOrderAsync(string orderId, decimal newQty, decimal? newLimitPrice, CancellationToken cancellationToken = default)
        {
            var order = Require(orderId) with { Qty = newQty, LimitPrice = newLimitPrice };
            _orders.Update(order);
            return Task.FromResult(Report(order, OrderStatus.PendingReplace, LeavesQty: newQty, CumQty: 0m, AvgPx: null, RejectReason: null));
        }

        public Task<Order?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.GetById(orderId));

        public Task<IEnumerable<Order>> GetOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.GetByClientId(clientId));

        public Task<IEnumerable<Order>> GetOpenOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.All.Where(o => o.Status is OrderStatus.New or OrderStatus.PartiallyFilled));

        private Order Require(string orderId)
            => _orders.GetById(orderId) ?? throw new KeyNotFoundException($"Order '{orderId}' not found.");

        private static ExecutionReport Report(
            Order order,
            OrderStatus status,
            decimal LeavesQty,
            decimal CumQty,
            decimal? AvgPx,
            string? RejectReason)
            => new(
                order.OrderId,
                order.ClientId,
                order.InstrumentId,
                order.Side,
                order.Type,
                order.TimeInForce,
                order.Qty,
                order.LimitPrice,
                status,
                LeavesQty,
                CumQty,
                AvgPx,
                LastPx: null,
                LastQty: null,
                ExecutionId: Guid.NewGuid().ToString("N"),
                RejectReason,
                DateTimeOffset.UtcNow);
    }

    private sealed class TestFixMessageRepository : IFixMessageRepository
    {
        private readonly List<FixMessage> _messages = new();

        public IReadOnlyList<FixMessage> All => _messages;

        public Task SaveAsync(FixMessage message, CancellationToken cancellationToken = default)
        {
            _messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<FixMessage?> GetByClOrdIdAsync(string clOrdId, CancellationToken cancellationToken = default)
            => Task.FromResult(_messages.LastOrDefault(m => m.ClOrdId == clOrdId));

        public Task<FixMessage?> GetLatestByOrderIdAsync(string orderId, CancellationToken cancellationToken = default)
            => Task.FromResult(_messages.LastOrDefault(m =>
                m.Type == FixMessageType.ExecutionReport && (m.ClOrdId == orderId || m.RefClOrdId == orderId)));
    }
}
