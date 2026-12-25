namespace BEX.Settlement.Domain;

/// <summary>
/// Repository for settlement instruction persistence and retrieval.
/// </summary>
public interface ISettlementRepository
{
    /// <summary>
    /// Adds a new settlement instruction.
    /// </summary>
    void Add(SettlementInstruction instruction);

    /// <summary>
    /// Gets a settlement instruction by its ID.
    /// </summary>
    SettlementInstruction? GetById(string settlementId);

    /// <summary>
    /// Gets all settlement instructions for a client.
    /// </summary>
    IEnumerable<SettlementInstruction> GetByClientId(string clientId);

    /// <summary>
    /// Gets all settlement instructions for a trade.
    /// </summary>
    IEnumerable<SettlementInstruction> GetByTradeId(string tradeId);

    /// <summary>
    /// Gets all settlement instructions matching a status.
    /// </summary>
    IEnumerable<SettlementInstruction> GetByStatus(SettlementStatus status);

    /// <summary>
    /// Gets all settlement instructions still awaiting settlement (not yet final).
    /// </summary>
    IEnumerable<SettlementInstruction> GetPending();

    /// <summary>
    /// Updates an existing settlement instruction.
    /// </summary>
    bool Update(SettlementInstruction instruction);
}
