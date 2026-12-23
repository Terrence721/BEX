using System.Text.Json.Serialization;

namespace BEX.Analytics.Domain;

/// <summary>
/// Transaction cost analysis (TCA) event wire contract — the JSON payload the
/// Analytics service streams out to Pub/Sub and that lands in BigQuery
/// (bex_analytics.bex_tca). Property names are camelCase; BigQuery's raw-JSON
/// streaming ingest maps them to snake_case columns.
///
/// The bps/shortfall figures are computed up-front from the TcaRecord so the
/// BigQuery dashboard views only need GROUP BY/AVG/SUM — no re-derivation of
/// the TCA math at query time.
/// </summary>
public sealed record TcaEvent
{
    [JsonPropertyName("tradeId")] public required string TradeId { get; init; }

    [JsonPropertyName("orderId")] public required string OrderId { get; init; }

    [JsonPropertyName("clientId")] public required string ClientId { get; init; }

    [JsonPropertyName("instrumentId")] public required string InstrumentId { get; init; }

    [JsonPropertyName("arrivalPrice")] public decimal ArrivalPrice { get; init; }

    [JsonPropertyName("executionPrice")] public decimal ExecutionPrice { get; init; }

    [JsonPropertyName("quantity")] public decimal Quantity { get; init; }

    [JsonPropertyName("commission")] public decimal Commission { get; init; }

    [JsonPropertyName("slippageBps")] public decimal SlippageBps { get; init; }

    [JsonPropertyName("implementationShortfall")] public decimal ImplementationShortfall { get; init; }

    [JsonPropertyName("implementationShortfallBps")] public decimal ImplementationShortfallBps { get; init; }

    [JsonPropertyName("atUtc")] public required DateTimeOffset AtUtc { get; init; }

    /// <summary>
    /// Maps a TCA record onto the Pub/Sub wire contract. Slippage and
    /// implementation-shortfall figures are carried pre-computed.
    /// </summary>
    public static TcaEvent From(TcaRecord record) => new()
    {
        TradeId = record.TradeId,
        OrderId = record.OrderId,
        ClientId = record.ClientId,
        InstrumentId = record.InstrumentId,
        ArrivalPrice = record.ArrivalPrice,
        ExecutionPrice = record.ExecutionPrice,
        Quantity = record.Quantity,
        Commission = record.Commission,
        SlippageBps = record.SlippageBps,
        ImplementationShortfall = record.ImplementationShortfall,
        ImplementationShortfallBps = record.ImplementationShortfallBps,
        AtUtc = record.ExecutedAt,
    };
}
