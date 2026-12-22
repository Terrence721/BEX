namespace BEX.OMS.Domain;

/// <summary>
/// Order lifecycle status.
/// </summary>
public enum OrderStatus
{
    New,
    PendingNew,
    Working,
    PartiallyFilled,
    Filled,
    Cancelled,
    Rejected,
    Expired,
    PendingCancel,
    PendingReplace
}