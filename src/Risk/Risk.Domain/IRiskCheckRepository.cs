namespace BEX.Risk.Domain;

/// <summary>
/// Repository for risk check persistence and retrieval.
/// </summary>
public interface IRiskCheckRepository
{
    /// <summary>
    /// Gets a risk check by its ID.
    /// </summary>
    RiskCheck? GetById(string checkId);

    /// <summary>
    /// Gets all risk checks for an order.
    /// </summary>
    IEnumerable<RiskCheck> GetByOrderId(string orderId);

    /// <summary>
    /// Gets all risk checks for a client.
    /// </summary>
    IEnumerable<RiskCheck> GetByClientId(string clientId);

    /// <summary>
    /// Gets risk checks matching a status filter.
    /// </summary>
    IEnumerable<RiskCheck> GetByStatus(RiskStatus status);

    /// <summary>
    /// Adds a new risk check.
    /// </summary>
    void Add(RiskCheck check);

    /// <summary>
    /// Removes a risk check.
    /// </summary>
    bool Remove(string checkId);
}
