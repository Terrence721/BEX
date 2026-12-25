namespace BEX.Risk.Domain;

/// <summary>
/// A risk breach alert — raised when a risk check fails or breaches a threshold.
/// Used for real-time risk breach monitoring and post-trade surveillance.
/// </summary>
public sealed record RiskBreach(
    string BreachId,
    string OrderId,
    string ClientId,
    string InstrumentId,
    RiskCheckType CheckType,
    RiskSeverity Severity,
    string Reason,
    decimal LimitValue,
    decimal ActualValue,
    DateTimeOffset BreachedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one,
    /// so a breach is always attributable to the moment it was detected.
    /// </summary>
    public DateTimeOffset BreachedAt { get; init; } = BreachedAtUtc == default ? DateTimeOffset.UtcNow : BreachedAtUtc;

    /// <summary>
    /// Whether the breach has been acknowledged by a risk officer.
    /// </summary>
    public bool IsAcknowledged { get; init; }
}

/// <summary>
/// Severity of a risk breach.
/// </summary>
public enum RiskSeverity
{
    Warning,
    Critical
}

/// <summary>
/// Repository for risk breach persistence and retrieval.
/// </summary>
public interface IRiskBreachRepository
{
    /// <summary>
    /// Adds a new risk breach record.
    /// </summary>
    void Add(RiskBreach breach);

    /// <summary>
    /// Gets all risk breaches for a client.
    /// </summary>
    IEnumerable<RiskBreach> GetByClientId(string clientId);

    /// <summary>
    /// Gets all risk breaches matching a severity.
    /// </summary>
    IEnumerable<RiskBreach> GetBySeverity(RiskSeverity severity);

    /// <summary>
    /// Gets all unacknowledged risk breaches.
    /// </summary>
    IEnumerable<RiskBreach> GetUnacknowledged();

    /// <summary>
    /// Marks a breach as acknowledged.
    /// </summary>
    bool Acknowledge(string breachId);
}
