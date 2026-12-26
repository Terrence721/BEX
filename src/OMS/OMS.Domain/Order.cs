using System.Text.Json.Serialization;

namespace BEX.OMS.Domain;

/// <summary>
/// Represents a client order in the OMS.
/// </summary>
public sealed record Order(
    string OrderId,
    string ClientId,
    string InstrumentId,
    OrderSide Side,
    decimal Qty,
    // No `= default` parameter default: a non-nullable DateTimeOffset default of
    // `default` makes System.Text.Json's JsonSchemaExporter (OpenAPI export) throw
    // "The JSON value could not be converted to System.DateTimeOffset" when serializing
    // the default value to the schema. Callers that want the auto-stamp omit nothing —
    // they pass `default` explicitly, which the init property below stamps to UtcNow.
    DateTimeOffset CreatedAt,
    OrderType Type = OrderType.Market,
    decimal? LimitPrice = null,
    TimeInForce TimeInForce = TimeInForce.Day,
    OrderStatus Status = OrderStatus.New)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one, so an order
    /// is always attributable to the moment it entered the OMS.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = CreatedAt == default ? DateTimeOffset.UtcNow : CreatedAt;
}

/// <summary>
/// FIX message types used in the OMS for third-party connectivity.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FixMessageType
{
    OrderSingle = 1,
    OrderCancelReplace = 35, // 35 is the standard tag, but we use the name
    OrderCancel = 4,
    OrderStatusRequest = 9,
    ExecutionReport = 8,
}


/// <summary>
/// Order side (buy or sell).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderSide
{
    Buy,
    Sell
}

/// <summary>
/// Order type (market or limit).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderType
{
    Market,
    Limit
}

/// <summary>
/// Time-in-force for the order.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TimeInForce
{
    Day,
    GTC,
    IOC,
    FOK
}