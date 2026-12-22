namespace BEX.Risk.Domain;

/// <summary>
/// Repository for risk limit persistence and retrieval.
/// </summary>
public interface IRiskLimitRepository
{
    /// <summary>
    /// Gets a risk limit by its ID.
    /// </summary>
    RiskLimit? GetById(string limitId);

    /// <summary>
    /// Gets all risk limits for a client.
    /// </summary>
    IEnumerable<RiskLimit> GetByClientId(string clientId);

    /// <summary>
    /// Gets active risk limits for a client, optionally scoped to an instrument.
    /// </summary>
    IEnumerable<RiskLimit> GetActiveByClientId(string clientId, string? instrumentId = null);

    /// <summary>
    /// Gets all risk limits matching a limit type.
    /// </summary>
    IEnumerable<RiskLimit> GetByLimitType(RiskLimitType limitType);

    /// <summary>
    /// Adds a new risk limit.
    /// </summary>
    void Add(RiskLimit limit);

    /// <summary>
    /// Updates an existing risk limit.
    /// </summary>
    void Update(RiskLimit limit);

    /// <summary>
    /// Removes a risk limit.
    /// </summary>
    bool Remove(string limitId);
}
