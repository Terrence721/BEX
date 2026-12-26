using System.Text.Json.Serialization;

namespace BEX.OMS.Domain;

/// <summary>
/// Order lifecycle status.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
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

/// <summary>
/// Client classification for regulatory and tiering purposes.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ClientType
{
    /// <summary>
    /// Institutional client (e.g., hedge fund, bank, pension fund).
    /// </summary>
    Institutional,

    /// <summary>
    /// Corporate client (company treasury, enterprise FX desk).
    /// </summary>
    Corporate,

    /// <summary>
    /// Retail client (individual trader).
    /// </summary>
    Retail
}