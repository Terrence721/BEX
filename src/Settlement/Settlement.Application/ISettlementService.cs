namespace BEX.Settlement.Application;

using BEX.Settlement.Domain;

/// <summary>
/// Application service for post-trade settlement operations.
/// </summary>
public interface ISettlementService
{
    /// <summary>
    /// Creates a new settlement instruction for a filled trade. The settlement date
    /// defaults to T+2 spot when not supplied.
    /// </summary>
    Task<SettlementInstruction> CreateInstructionAsync(
        string tradeId,
        string orderId,
        string clientId,
        string instrumentId,
        string side,
        decimal execPrice,
        decimal execQty,
        string counterparty,
        string ssiReference,
        SettlementMethod method,
        DateTimeOffset? settlementDateUtc = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a settlement instruction by its ID.
    /// </summary>
    Task<SettlementInstruction?> GetByIdAsync(
        string settlementId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all settlement instructions for a client.
    /// </summary>
    Task<IEnumerable<SettlementInstruction>> GetByClientAsync(
        string clientId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all settlement instructions for a trade.
    /// </summary>
    Task<IEnumerable<SettlementInstruction>> GetByTradeAsync(
        string tradeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all settlement instructions matching a status.
    /// </summary>
    Task<IEnumerable<SettlementInstruction>> GetByStatusAsync(
        SettlementStatus status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all settlement instructions still awaiting settlement.
    /// </summary>
    Task<IEnumerable<SettlementInstruction>> GetPendingAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirms a pending instruction. Returns false when the instruction does not
    /// exist or is not in Pending state.
    /// </summary>
    Task<bool> ConfirmAsync(
        string settlementId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a confirmed instruction as settled and publishes a <c>trade.settled</c>
    /// event. Returns false when the instruction does not exist or is not Confirmed.
    /// </summary>
    Task<bool> SettleAsync(
        string settlementId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks an instruction as failed with a reason and publishes the failure event.
    /// Returns false when the instruction does not exist or is already final.
    /// </summary>
    Task<bool> FailAsync(
        string settlementId,
        string reason,
        CancellationToken cancellationToken = default);
}
