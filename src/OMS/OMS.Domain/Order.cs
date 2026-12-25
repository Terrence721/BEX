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
    OrderType Type = OrderType.Market,
    decimal? LimitPrice = null,
    TimeInForce TimeInForce = TimeInForce.Day,
    OrderStatus Status = OrderStatus.New,
    DateTimeOffset CreatedAt = default)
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
public enum OrderSide
{
    Buy,
    Sell
}

/// <summary>
/// Order type (market or limit).
/// </summary>
public enum OrderType
{
    Market,
    Limit
}

/// <summary>
/// Time-in-force for the order.
/// </summary>
public enum TimeInForce
{
    Day,
    GTC,
    IOC,
    FOK
}