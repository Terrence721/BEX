using System.Text.Json.Serialization;

namespace BEX.Settlement.Domain;

/// <summary>
/// Settlement event wire contract — the JSON payload the Settlement service
/// publishes to the <c>trade.settled</c> Pub/Sub topic when a settlement
/// instruction reaches a terminal state (Settled / Failed).
/// </summary>
public sealed record SettlementEvent
{
    [JsonPropertyName("settlementId")] public required string SettlementId { get; init; }

    [JsonPropertyName("tradeId")] public required string TradeId { get; init; }

    [JsonPropertyName("orderId")] public required string OrderId { get; init; }

    [JsonPropertyName("clientId")] public required string ClientId { get; init; }

    [JsonPropertyName("instrumentId")] public required string InstrumentId { get; init; }

    [JsonPropertyName("side")] public required string Side { get; init; }

    [JsonPropertyName("status")] public required string Status { get; init; }

    [JsonPropertyName("notional")] public decimal Notional { get; init; }

    [JsonPropertyName("settlementDateUtc")] public required DateTimeOffset SettlementDateUtc { get; init; }

    [JsonPropertyName("settledAtUtc")] public DateTimeOffset? SettledAtUtc { get; init; }

    [JsonPropertyName("failureReason")] public string? FailureReason { get; init; }

    [JsonPropertyName("atUtc")] public required DateTimeOffset AtUtc { get; init; }

    /// <summary>
    /// Maps a settlement instruction onto the Pub/Sub wire contract.
    /// </summary>
    public static SettlementEvent From(SettlementInstruction instruction) => new()
    {
        SettlementId = instruction.SettlementId,
        TradeId = instruction.TradeId,
        OrderId = instruction.OrderId,
        ClientId = instruction.ClientId,
        InstrumentId = instruction.InstrumentId,
        Side = instruction.Side,
        Status = instruction.Status.ToString(),
        Notional = instruction.Notional,
        SettlementDateUtc = instruction.SettlementDateUtc,
        SettledAtUtc = instruction.SettledAtUtc,
        FailureReason = instruction.FailureReason,
        AtUtc = DateTimeOffset.UtcNow,
    };
}
