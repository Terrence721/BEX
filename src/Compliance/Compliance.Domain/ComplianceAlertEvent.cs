using System.Text.Json.Serialization;

namespace BEX.Compliance.Domain;

/// <summary>
/// Wire-record for compliance alert events published to the settlement backbone.
/// The Settlement service and its tests run hermetically — this GCP-free
/// record mirrors the <c>SettlementEvent</c> contract so the two bounded
/// contexts can interoperate without either project referencing the other.
/// </summary>
public sealed record ComplianceAlertEvent
{
    [JsonPropertyName("alertId")] public required string AlertId { get; init; }

    [JsonPropertyName("orderId")] public required string OrderId { get; init; }

    [JsonPropertyName("clientId")] public required string ClientId { get; init; }

    [JsonPropertyName("instrumentId")] public required string InstrumentId { get; init; }

    [JsonPropertyName("ruleId")] public required string RuleId { get; init; }

    [JsonPropertyName("checkType")] public required string CheckType { get; init; }

    [JsonPropertyName("severity")] public required string Severity { get; init; }

    [JsonPropertyName("reason")] public required string Reason { get; init; }

    [JsonPropertyName("limitValue")] public decimal LimitValue { get; init; }

    [JsonPropertyName("actualValue")] public decimal ActualValue { get; init; }

    [JsonPropertyName("detectedAtUtc")] public required DateTimeOffset DetectedAtUtc { get; init; }

    [JsonPropertyName("acknowledged")] public bool Acknowledged { get; init; }

    [JsonPropertyName("atUtc")] public required DateTimeOffset AtUtc { get; init; }

    /// <summary>
    /// Maps a <c>SurveillanceAlert</c> onto the wire contract.
    /// </summary>
    public static ComplianceAlertEvent From(SurveillanceAlert alert) => new()
    {
        AlertId = alert.AlertId,
        OrderId = alert.OrderId,
        ClientId = alert.ClientId,
        InstrumentId = alert.InstrumentId,
        RuleId = alert.RuleId,
        CheckType = alert.CheckType,
        Severity = alert.Severity.ToString(),
        Reason = alert.Reason,
        LimitValue = alert.LimitValue,
        ActualValue = alert.ActualValue,
        DetectedAtUtc = alert.DetectedAtUtc,
        Acknowledged = alert.IsAcknowledged,
        AtUtc = DateTimeOffset.UtcNow,
    };
}