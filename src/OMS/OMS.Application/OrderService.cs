using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Implementation of order operations using the order repository.
/// </summary>
public sealed class OrderService : IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IExecutionReportRepository _executionReportRepository;
    private readonly ITradeEventPublisher? _tradeEventPublisher;

    public OrderService(
        IOrderRepository orderRepository,
        IExecutionReportRepository executionReportRepository,
        ITradeEventPublisher? tradeEventPublisher = null)
    {
        _orderRepository = orderRepository;
        _executionReportRepository = executionReportRepository;
        _tradeEventPublisher = tradeEventPublisher;
    }

    private void Publish(ExecutionReport report) =>
        _tradeEventPublisher?.Publish(TradeEvent.From(report));

    public Task<ExecutionReport> SubmitOrderAsync(Order order, CancellationToken cancellationToken = default)
    {
        // At-least-once delivery means the same order id can arrive more than once.
        // A duplicate is idempotent: return the existing order's latest execution
        // report instead of re-adding and re-publishing, so downstream consumers
        // (risk, analytics) do not double-count the trade.
        var existing = _orderRepository.GetById(order.OrderId);
        if (existing is not null)
        {
            var existingReport = _executionReportRepository.GetLatestByOrderId(order.OrderId)
                ?? throw new InvalidOperationException($"No execution report found for order '{order.OrderId}'.");
            return Task.FromResult(existingReport);
        }

        _orderRepository.Add(order);

        var report = new ExecutionReport(
            order.OrderId,
            order.ClientId,
            order.InstrumentId,
            order.Side,
            order.Type,
            order.TimeInForce,
            order.Qty,
            order.LimitPrice,
            OrderStatus.New,
            order.Qty,
            0m,
            null,
            null,
            null,
            null,
            null,
            DateTimeOffset.UtcNow);

        _executionReportRepository.Add(report);
        Publish(report);
        return Task.FromResult(report);
    }

    public Task<ExecutionReport> CancelOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        var order = _orderRepository.GetById(orderId)
            ?? throw new InvalidOperationException($"Order '{orderId}' not found.");

        if (order.Status is OrderStatus.Filled or OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Expired)
        {
            throw new InvalidOperationException($"Order '{orderId}' is in terminal status '{order.Status}' and cannot be cancelled.");
        }

        // Persist the cancellation on the order itself, otherwise a later GET still reports
        // the order as live and only the report stream shows the cancel.
        _orderRepository.Update(order with { Status = OrderStatus.Cancelled });

        var report = new ExecutionReport(
            order.OrderId,
            order.ClientId,
            order.InstrumentId,
            order.Side,
            order.Type,
            order.TimeInForce,
            order.Qty,
            order.LimitPrice,
            OrderStatus.Cancelled,
            0m,
            order.Qty,
            null,
            null,
            null,
            null,
            "Cancelled by client",
            DateTimeOffset.UtcNow);

        _executionReportRepository.Add(report);
        Publish(report);
        return Task.FromResult(report);
    }

    public Task<ExecutionReport> ReplaceOrderAsync(string orderId, decimal newQty, decimal? newLimitPrice, CancellationToken cancellationToken = default)
    {
        var order = _orderRepository.GetById(orderId)
            ?? throw new InvalidOperationException($"Order '{orderId}' not found.");

        if (order.Status is OrderStatus.Filled or OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Expired)
        {
            throw new InvalidOperationException($"Order '{orderId}' is in terminal status '{order.Status}' and cannot be replaced.");
        }

        var oldQty = order.Qty;
        var oldLimitPrice = order.LimitPrice;

        // Create a new order with updated values (orders are immutable records)
        var updatedOrder = order with
        {
            Qty = newQty,
            LimitPrice = newLimitPrice ?? order.LimitPrice,
            Status = OrderStatus.PendingReplace
        };

        _orderRepository.Update(updatedOrder);

        var report = new ExecutionReport(
            order.OrderId,
            order.ClientId,
            order.InstrumentId,
            order.Side,
            order.Type,
            order.TimeInForce,
            updatedOrder.Qty,
            updatedOrder.LimitPrice,
            OrderStatus.PendingReplace,
            updatedOrder.Qty,
            0m,
            null,
            null,
            null,
            null,
            $"Replace: Qty {oldQty}->{newQty}" + (newLimitPrice.HasValue ? $", Price {oldLimitPrice}->{newLimitPrice}" : ""),
            DateTimeOffset.UtcNow);

        _executionReportRepository.Add(report);
        Publish(report);
        return Task.FromResult(report);
    }

    public Task<Order?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_orderRepository.GetById(orderId));
    }

    public Task<IEnumerable<Order>> GetOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_orderRepository.GetByClientId(clientId));
    }

    public Task<IEnumerable<Order>> GetOpenOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default)
    {
        var openStatuses = new[] { OrderStatus.New, OrderStatus.PendingNew, OrderStatus.Working, OrderStatus.PartiallyFilled, OrderStatus.PendingCancel, OrderStatus.PendingReplace };
        var orders = _orderRepository.GetByClientId(clientId).Where(o => openStatuses.Contains(o.Status));
        return Task.FromResult(orders);
    }
}