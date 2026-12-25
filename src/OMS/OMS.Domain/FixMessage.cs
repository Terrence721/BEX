using System.Text.Json.Serialization;

namespace BEX.OMS.Domain;

/// <summary>
/// A FIX message with standard tags.
/// </summary>
public sealed record FixMessage
{
    [JsonPropertyName("8")] public FixMessageType? Type { get; init; }
    [JsonPropertyName("11")] public string? ClOrdId { get; init; }       // Order ID
    [JsonPropertyName("55")] public string? InstrumentId { get; init; }
    [JsonPropertyName("54")] public OrderSide? Side { get; init; }
    [JsonPropertyName("38")] public decimal? Qty { get; init; }
    [JsonPropertyName("40")] public OrderType? OrderType { get; init; }
    [JsonPropertyName("44")] public decimal? LimitPrice { get; init; }
    [JsonPropertyName("59")] public TimeInForce? TimeInForce { get; init; }
    [JsonPropertyName("39")] public OrderStatus? Status { get; init; }
    [JsonPropertyName("198")] public string? Text { get; init; }
    [JsonPropertyName("58")] public string? RefClOrdId { get; init; }     // OrigClOrdId for cancels
    [JsonPropertyName("150")] public OrderStatus? ExecType { get; init; }
    [JsonPropertyName("151")] public decimal? LeavesQty { get; init; }
    [JsonPropertyName("14")] public string? Currency { get; init; }
    [JsonPropertyName("31")] public decimal? AvgPrice { get; init; }
    [JsonPropertyName("32")] public decimal? Commission { get; init; }
    [JsonPropertyName("60")] public string? SendingTime { get; init; }
    [JsonPropertyName("52")] public string? TransactTime { get; init; }
    [JsonPropertyName("47")] public string? OrderOrigClOrdId { get; init; }
    [JsonPropertyName("49")] public string? ClientId { get; init; }      // SenderCompID — the client on the FIX session
}