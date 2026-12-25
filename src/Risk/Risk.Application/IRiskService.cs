using BEX.Risk.Domain;

namespace BEX.Risk.Application;

/// <summary>
/// Application service for risk check and risk limit operations.
/// </summary>
public interface IRiskService
{
    /// <summary>
    /// Runs all active pre-trade risk checks against an order.
    /// </summary>
    Task<IEnumerable<RiskCheck>> CheckRiskAsync(string orderId, string clientId, string instrumentId,
        RiskCheckType? checkType = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all risk checks for an order.
    /// </summary>
    Task<IEnumerable<RiskCheck>> GetRiskChecksByOrderAsync(string orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all risk checks for a client.
    /// </summary>
    Task<IEnumerable<RiskCheck>> GetRiskChecksByClientAsync(string clientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets risk checks matching a status filter.
    /// </summary>
    Task<IEnumerable<RiskCheck>> GetRiskChecksByStatusAsync(RiskStatus status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all active risk limits for a client.
    /// </summary>
    Task<IEnumerable<RiskLimit>> GetActiveRiskLimitsAsync(string clientId, string? instrumentId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets (creates or updates) a risk limit for a client.
    /// </summary>
    Task<RiskLimit> SetRiskLimitAsync(RiskLimit limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a risk limit.
    /// </summary>
    Task<bool> RemoveRiskLimitAsync(string limitId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates Basel III required capital for a client's exposure.
    /// </summary>
    Task<BaselIIICapital> CalculateCapitalAsync(string clientId, decimal exposureAtDefault,
        decimal riskWeight, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all risk breaches for a client.
    /// </summary>
    Task<IEnumerable<RiskBreach>> GetRiskBreachesByClientAsync(string clientId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all risk breaches matching a severity.
    /// </summary>
    Task<IEnumerable<RiskBreach>> GetRiskBreachesBySeverityAsync(RiskSeverity severity,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all unacknowledged risk breaches.
    /// </summary>
    Task<IEnumerable<RiskBreach>> GetUnacknowledgedRiskBreachesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Acknowledges a risk breach.
    /// </summary>
    Task<bool> AcknowledgeRiskBreachAsync(string breachId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Correlates one executed fill against the client's active risk limits.
    /// </summary>
    Task<IReadOnlyList<RiskBreach>> CorrelateExecutionAsync(ExecutionCorrelationEvent executionEvent,
        CancellationToken cancellationToken = default);
}
