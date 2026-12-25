namespace BEX.Settlement.Domain;

/// <summary>
/// A post-trade settlement instruction — the settlement leg created from a filled
/// trade. Captures the CLS / correspondent / bilateral instructions, confirmation
/// state and the settlement date (T+2 spot for FX by default).
/// </summary>
public sealed record SettlementInstruction(
    string SettlementId,
    string TradeId,
    string OrderId,
    string ClientId,
    string InstrumentId,
    string Side,
    decimal ExecPrice,
    decimal ExecQty,
    string Counterparty,
    string SsiReference,
    SettlementMethod Method,
    DateTimeOffset TradeDateUtc,
    DateTimeOffset SettlementDateUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one, so an
    /// instruction is only attributable to the moment it was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Lifecycle status — starts Pending and moves through Confirmed → Settled (or Failed).
    /// </summary>
    public SettlementStatus Status { get; init; } = SettlementStatus.Pending;

    /// <summary>
    /// UTC time the instruction was confirmed by the counterparty, if confirmed.
    /// </summary>
    public DateTimeOffset? ConfirmedAtUtc { get; init; }

    /// <summary>
    /// UTC time the trade settled on the settlement rail, if settled.
    /// </summary>
    public DateTimeOffset? SettledAtUtc { get; init; }

    /// <summary>
    /// Reason the instruction failed, if it failed.
    /// </summary>
    public string? FailureReason { get; init; }

    /// <summary>
    /// Notional value of the settlement leg: execution price × execution quantity.
    /// </summary>
    public decimal Notional => ExecPrice * ExecQty;

    /// <summary>
    /// Whether the instruction has reached a terminal state (Settled or Failed).
    /// </summary>
    public bool IsFinal => Status is SettlementStatus.Settled or SettlementStatus.Failed;
}
