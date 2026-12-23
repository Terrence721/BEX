namespace BEX.Compliance.Domain;

/// <summary>
/// A compliance/surveillance alert — raised when an order, trade, or client activity
/// breaches a compliance rule (e.g. insider-dealing watch list match, unauthorized
/// client, prohibited instrument, or excessive trading volume).
/// Used for real-time trade surveillance and post-trade compliance monitoring.
/// </summary>
public sealed record SurveillanceAlert(
    string AlertId,
    string OrderId,
    string ClientId,
    string InstrumentId,
    string RuleId,
    string CheckType,
    SurveillanceSeverity Severity,
    string Reason,
    decimal LimitValue,
    decimal ActualValue,
    DateTimeOffset DetectedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one,
    /// so an alert is only attributable to the moment it was detected.
    /// </summary>
    public DateTimeOffset DetectedAt { get; init; } = DetectedAtUtc == default ? DateTimeOffset.UtcNow : DetectedAtUtc;

    /// <summary>
    /// Whether the alert has been acknowledged by a composition officer.
    /// </summary>
    public bool IsAcknowledged { get; init; }
}
