namespace BEX.Settlement.Infrastructure;

using BEX.Settlement.Domain;

/// <summary>
/// In-memory implementation of ISettlementRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemorySettlementRepository : ISettlementRepository
{
    private readonly Dictionary<string, SettlementInstruction> _instructions = new(StringComparer.OrdinalIgnoreCase);

    public void Add(SettlementInstruction instruction)
    {
        if (_instructions.ContainsKey(instruction.SettlementId))
            throw new InvalidOperationException($"Settlement instruction '{instruction.SettlementId}' already exists.");
        _instructions[instruction.SettlementId] = instruction;
    }

    public SettlementInstruction? GetById(string settlementId) =>
        _instructions.TryGetValue(settlementId, out var instruction) ? instruction : null;

    public IEnumerable<SettlementInstruction> GetByClientId(string clientId) =>
        _instructions.Values.Where(i => string.Equals(i.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<SettlementInstruction> GetByTradeId(string tradeId) =>
        _instructions.Values.Where(i => string.Equals(i.TradeId, tradeId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<SettlementInstruction> GetByStatus(SettlementStatus status) =>
        _instructions.Values.Where(i => i.Status == status);

    public IEnumerable<SettlementInstruction> GetPending() =>
        _instructions.Values.Where(i => !i.IsFinal);

    public bool Update(SettlementInstruction instruction)
    {
        if (!_instructions.ContainsKey(instruction.SettlementId))
            return false;

        _instructions[instruction.SettlementId] = instruction;
        return true;
    }
}
