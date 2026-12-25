using System.Text.Json.Serialization;

namespace BEX.OMS.Domain;

/// <summary>
/// A trade event published by the OMS into the analytics Pub/Sub topic (Phase 6.3).
/// The JSON property names are the Pub/Sub wire contract that the managed BigQuery
/// streaming destination ingests; TCA queries key off ClientId + InstrumentId, with
/// Price/Qty/Commission available when a fill flows through.
/// </summary>
public sealed record TradeEvent
{
    [JsonPropertyName("orderId")] public required string OrderId { get; init; }
    [JsonPropertyName("clientId")] public required string ClientId { get; init; }    // FIX tag 49 (SenderCompID)
    [JsonPropertyName("instrumentId")] public required string InstrumentId { get; init; }
    [JsonPropertyName("side")] public required string Side { get; init; }
    [JsonPropertyName("status")] public required string Status { get; init; }
    [JsonPropertyName("qty")] public required decimal Qty { get; init; }
    [JsonPropertyName("price")] public decimal? Price { get; init; }
    [JsonPropertyName("commission")] public decimal? Commission { get; init; }
    [JsonPropertyName("rejectReason")] public string? RejectReason { get; init; }
    [JsonPropertyName("atUtc")] public required DateTimeOffset AtUtc { get; init; }

    /// <summary>
    /// Maps an OMS execution report to the Pub/Sub trade-event contract. Price is the
    /// fill price (average, falling back to last) when the report carries one; lifecycle
    /// transitions (New / Cancelled / PendingReplace) carry no price.
    /// </summary>
    public static TradeEvent From(ExecutionReport report) => new()
    {
        OrderId = report.OrderId,
        ClientId = report.ClientId,
        InstrumentId = report.InstrumentId,
        Side = report.Side.ToString(),
        Status = report.Status.ToString(),
        Qty = report.CumQty > 0m ? report.CumQty : report.Qty,
        Price = report.AvgPx ?? report.LastPx,
        // The FIX fill path (tag 32) will populate commission when fills flow through the OMS.
        Commission = null,
        RejectReason = report.RejectReason,
        AtUtc = report.TransactTime,
    };
}
