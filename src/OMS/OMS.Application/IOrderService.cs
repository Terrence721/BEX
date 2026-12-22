using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Application service for order operations.
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Submits a new order to the OMS.
    /// </summary>
    Task<ExecutionReport> SubmitOrderAsync(Order order, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels an existing order.
    /// </summary>
    Task<ExecutionReport> CancelOrderAsync(string orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces (modifies) an existing order.
    /// </summary>
    Task<ExecutionReport> ReplaceOrderAsync(string orderId, decimal newQty, decimal? newLimitPrice, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an order by ID.
    /// </summary>
    Task<Order?> GetOrderAsync(string orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all orders for a client.
    /// </summary>
    Task<IEnumerable<Order>> GetOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all open (working/partially filled) orders for a client.
    /// </summary>
    Task<IEnumerable<Order>> GetOpenOrdersByClientAsync(string clientId, CancellationToken cancellationToken = default);
}