namespace BEX.Compliance.Application;

using BEX.Compliance.Domain;

/// <summary>
/// Application service for compliance/surveillance operations.
/// </summary>
public interface ISurveillanceService
{
    /// <summary>
    /// Records a new surveillance alert against an order/trade.
    /// </summary>
    Task<SurveillanceAlert> RecordAlertAsync(
        string orderId,
        string clientId,
        string instrumentId,
        string ruleId,
        string checkType,
        SurveillanceSeverity severity,
        string reason,
        decimal limitValue,
        decimal actualValue,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all surveillance alerts for a client.
    /// </summary>
    Task<IEnumerable<SurveillanceAlert>> GetAlertsByClientAsync(
        string clientId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all surveillance alerts matching a severity.
    /// </summary>
    Task<IEnumerable<SurveillanceAlert>> GetAlertsBySeverityAsync(
        SurveillanceSeverity severity,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all surveillance alerts matching a check type.
    /// </summary>
    Task<IEnumerable<SurveillanceAlert>> GetAlertsByCheckTypeAsync(
        string checkType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all unacknowledged surveillance alerts.
    /// </summary>
    Task<IEnumerable<SurveillanceAlert>> GetUnacknowledgedAlertsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Acknowledges a surveillance alert.
    /// </summary>
    Task<bool> AcknowledgeAlertAsync(
        string alertId,
        CancellationToken cancellationToken = default);
}
