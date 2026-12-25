namespace BEX.Analytics.Domain;

/// <summary>
/// Transaction cost analysis (TCA) record for a single filled order. Captures the
/// gap between the arrival (decision) price and the execution price so strategy
/// owners and risk can measure slippage, implementation shortfall and market
/// impact over time.
/// </summary>
public sealed record TcaRecord(
    string TradeId,
    string OrderId,
    string ClientId,
    string InstrumentId,
    decimal ArrivalPrice,
    decimal ExecutionPrice,
    decimal Quantity,
    decimal Commission,
    DateTimeOffset ExecutedAtUtc)
{
    /// <summary>
    /// Stamped with the current UTC time when the caller does not supply one.
    /// </summary>
    public DateTimeOffset ExecutedAt { get; init; } = ExecutedAtUtc == default ? DateTimeOffset.UtcNow : ExecutedAtUtc;

    /// <summary>
    /// Slippage in price units (execution minus arrival). Positive means the
    /// trade cost more than the decision price.
    /// </summary>
    public decimal Slippage => ExecutionPrice - ArrivalPrice;

    /// <summary>
    /// Slippage in basis points relative to the arrival price.
    /// </summary>
    public decimal SlippageBps => ArrivalPrice == 0m ? 0m : (Slippage / ArrivalPrice) * 10000m;

    /// <summary>
    /// Implementation shortfall in the instrument's notional currency:
    /// (execution - arrival) × quantity + commission.
    /// </summary>
    public decimal ImplementationShortfall => Slippage * Quantity + Commission;

    /// <summary>
    /// Implementation shortfall in basis points of the arrival notional.
    /// </summary>
    public decimal ImplementationShortfallBps =>
        ArrivalPrice * Quantity == 0m ? 0m : (ImplementationShortfall / (ArrivalPrice * Quantity)) * 10000m;
}

/// <summary>
/// Aggregated TCA summary over a set of records for a single instrument or client.
/// </summary>
public sealed record TcaSummary(
    string Key,
    int TradeCount,
    decimal AverageSlippageBps,
    decimal TotalImplementationShortfall,
    decimal TotalCommission,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc);

/// <summary>
/// Repository interface for TCA records.
/// </summary>
public interface ITcaRepository
{
    void Add(TcaRecord record);
    IReadOnlyList<TcaRecord> GetByClient(string clientId);
    IReadOnlyList<TcaRecord> GetByInstrument(string instrumentId);
    IReadOnlyList<TcaRecord> GetAll();
}