namespace BEX.Compliance.Domain;

/// <summary>
/// Repository for compliance/surveillance alert persistence and retrieval.
/// </summary>
public interface ISurveillanceRepository
{
    /// <summary>
    /// Adds a new surveillance alert record.
    /// </summary>
    void Add(SurveillanceAlert alert);

    /// <summary>
    /// Gets all surveillance alerts for a client.
    /// </summary>
    IEnumerable<SurveillanceAlert> GetByClientId(string clientId);

    /// <summary>
    /// Gets all surveillance alerts matching a severity.
    /// </summary>
    IEnumerable<SurveillanceAlert> GetBySeverity(SurveillanceSeverity severity);

    /// <summary>
    /// Gets all surveillance alerts matching a check type.
    /// </summary>
    IEnumerable<SurveillanceAlert> GetByCheckType(string checkType);

    /// <summary>
    /// Gets all unacknowledged surveillance alerts.
    /// </summary>
    IEnumerable<SurveillanceAlert> GetUnacknowledged();

    /// <summary>
    /// Marks a surveillance alert as acknowledged.
    /// </summary>
    bool Acknowledge(string alertId);
}