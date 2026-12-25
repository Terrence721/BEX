namespace BEX.OMS.Domain;

/// <summary>
/// An execution report representing the current state of an order after a market event.
/// Mirrors FIX ExecutionReport (MsgType=8) semantics.
/// </summary>
public sealed record ExecutionReport(
    string OrderId,
    string ClientId,
    string InstrumentId,
    OrderSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    decimal Qty,
    decimal? LimitPrice,
    OrderStatus Status,
    decimal LeavesQty,
    decimal CumQty,
    decimal? AvgPx,
    decimal? LastPx,
    decimal? LastQty,
    string? ExecutionId,
    string? RejectReason,
    DateTimeOffset TransactTime);