using BEX.Risk.Domain;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// In-memory implementation of IRiskCheckRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemoryRiskCheckRepository : IRiskCheckRepository
{
    private readonly Dictionary<string, RiskCheck> _checks = new(StringComparer.OrdinalIgnoreCase);

    public RiskCheck? GetById(string checkId) =>
        _checks.TryGetValue(checkId, out var check) ? check : null;

    public IEnumerable<RiskCheck> GetByOrderId(string orderId) =>
        _checks.Values.Where(c => string.Equals(c.OrderId, orderId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<RiskCheck> GetByClientId(string clientId) =>
        _checks.Values.Where(c => string.Equals(c.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<RiskCheck> GetByStatus(RiskStatus status) =>
        _checks.Values.Where(c => c.Status == status);

    public void Add(RiskCheck check)
    {
        if (_checks.ContainsKey(check.CheckId))
            throw new InvalidOperationException($"Risk check '{check.CheckId}' already exists.");
        _checks[check.CheckId] = check;
    }

    public bool Remove(string checkId)
    {
        return _checks.Remove(checkId);
    }
}
