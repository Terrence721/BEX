using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// FIX session management and order routing for third-party venue connectivity.
/// Translates inbound FIX messages (OrderSingle, OrderCancelReplace, OrderCancel) into
/// OMS orders handled by <see cref="IOrderService"/>, and writes the resulting
/// ExecutionReport (MsgType=8) back out as a FIX message.
/// </summary>
public sealed class FixApplicationService : IFixApplicationService
{
    private readonly IOrderService _orderService;
    private readonly IFixMessageRepository _fixMessageRepo;
    private FixSessionState _sessionState = new FixSessionState();

    public FixSessionState SessionState => _sessionState;

    public FixApplicationService(IOrderService orderService, IFixMessageRepository fixMessageRepo)
    {
        _orderService = orderService;
        _fixMessageRepo = fixMessageRepo;
    }

    public async Task<Order> ProcessOrderSingleAsync(FixMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.ClOrdId))
            throw new InvalidOperationException("ClOrdId is required.");
        if (string.IsNullOrWhiteSpace(message.InstrumentId))
            throw new InvalidOperationException("InstrumentId is required.");
        if (string.IsNullOrWhiteSpace(message.ClientId))
            throw new InvalidOperationException("ClientId (SenderCompID) is required.");
        if (message.Qty is null or <= 0m)
            throw new InvalidOperationException("Qty must be greater than zero.");
        if (message.Side is null)
            throw new InvalidOperationException("Side is required.");

        var order = new Order(
            OrderId: message.ClOrdId,
            ClientId: message.ClientId,
            InstrumentId: message.InstrumentId,
            Side: message.Side.Value,
            Qty: message.Qty.Value,
            Type: message.OrderType ?? OrderType.Market,
            LimitPrice: message.LimitPrice,
            TimeInForce: message.TimeInForce ?? TimeInForce.Day,
            CreatedAt: default);

        await _fixMessageRepo.SaveAsync(message, cancellationToken);

        var report = await _orderService.SubmitOrderAsync(order, cancellationToken);
        await _fixMessageRepo.SaveAsync(ToFixExecutionReport(report), cancellationToken);

        return order;
    }

    public async Task<Order> ProcessOrderCancelReplaceAsync(FixMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.RefClOrdId))
            throw new InvalidOperationException("RefClOrdId is required for cancel/replace.");

        var original = await _orderService.GetOrderAsync(message.RefClOrdId, cancellationToken)
            ?? throw new InvalidOperationException($"Original order '{message.RefClOrdId}' not found.");

        var report = await _orderService.ReplaceOrderAsync(
            original.OrderId,
            message.Qty ?? original.Qty,
            message.LimitPrice ?? original.LimitPrice,
            cancellationToken);

        await _fixMessageRepo.SaveAsync(ToFixExecutionReport(report, message.RefClOrdId), cancellationToken);

        return await _orderService.GetOrderAsync(original.OrderId, cancellationToken) ?? original;
    }

    public async Task<Order> ProcessOrderCancelAsync(FixMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.RefClOrdId))
            throw new InvalidOperationException("RefClOrdId is required for cancel.");

        var original = await _orderService.GetOrderAsync(message.RefClOrdId, cancellationToken)
            ?? throw new InvalidOperationException($"Original order '{message.RefClOrdId}' not found.");

        var report = await _orderService.CancelOrderAsync(original.OrderId, cancellationToken);
        await _fixMessageRepo.SaveAsync(ToFixExecutionReport(report, message.RefClOrdId), cancellationToken);

        return await _orderService.GetOrderAsync(original.OrderId, cancellationToken) ?? original;
    }

    public async Task<FixMessage> SendExecutionReportAsync(FixMessage report)
    {
        // In a real implementation, this would write to the FIX socket.
        // For now, persist the report.
        await _fixMessageRepo.SaveAsync(report);
        return report;
    }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        _sessionState = new FixSessionState
        {
            IsConnected = true,
            LastHeartbeat = DateTimeOffset.UtcNow
        };
        // In production: establish TCP connection to FIX gateway (Apigee-terminating).
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _sessionState = new FixSessionState
        {
            IsConnected = false,
            LastHeartbeat = DateTimeOffset.UtcNow
        };
        // In production: gracefully terminate FIX session.
        return Task.CompletedTask;
    }

    private static FixMessage ToFixExecutionReport(ExecutionReport report, string? refClOrdId = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new FixMessage
        {
            Type = FixMessageType.ExecutionReport,
            ClOrdId = report.OrderId,
            ClientId = report.ClientId,
            RefClOrdId = refClOrdId,
            InstrumentId = report.InstrumentId,
            Side = report.Side,
            OrderType = report.Type,
            Qty = report.Qty,
            LimitPrice = report.LimitPrice,
            TimeInForce = report.TimeInForce,
            Status = report.Status,
            ExecType = report.Status,
            LeavesQty = report.LeavesQty,
            AvgPrice = report.AvgPx,
            Text = report.RejectReason,
            TransactTime = report.TransactTime.ToString("O"),
            SendingTime = now.ToString("O")
        };
    }
}
