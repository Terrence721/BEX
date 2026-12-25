namespace BEX.OMS.Domain;

/// <summary>
/// Repository for persisting and retrieving FIX messages.
/// Used by the FIX application service for order lifecycle tracking.
/// </summary>
public interface IFixMessageRepository
{
    /// <summary>
    /// Save a FIX message (execution report, order acknowledgment, etc.).
    /// </summary>
    Task SaveAsync(FixMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a FIX message by ClOrdId.
    /// </summary>
    Task<FixMessage?> GetByClOrdIdAsync(string clOrdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the latest execution report for an order.
    /// </summary>
    Task<FixMessage?> GetLatestByOrderIdAsync(string orderId, CancellationToken cancellationToken = default);
}
