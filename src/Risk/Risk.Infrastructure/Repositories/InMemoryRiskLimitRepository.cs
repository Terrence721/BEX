using BEX.Risk.Domain;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// In-memory implementation of IRiskLimitRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemoryRiskLimitRepository : IRiskLimitRepository
{
    private readonly Dictionary<string, RiskLimit> _limits = new(StringComparer.OrdinalIgnoreCase);

    public RiskLimit? GetById(string limitId) =>
        _limits.TryGetValue(limitId, out var limit) ? limit : null;

    public IEnumerable<RiskLimit> GetByClientId(string clientId) =>
        _limits.Values.Where(l => string.Equals(l.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<RiskLimit> GetActiveByClientId(string clientId, string? instrumentId = null) =>
        _limits.Values.Where(l =>
            string.Equals(l.ClientId, clientId, StringComparison.OrdinalIgnoreCase) &&
            l.IsActive &&
            (instrumentId is null || string.Equals(l.InstrumentId, instrumentId, StringComparison.OrdinalIgnoreCase) || l.InstrumentId is null));

    public IEnumerable<RiskLimit> GetByLimitType(RiskLimitType limitType) =>
        _limits.Values.Where(l => l.LimitType == limitType);

    public void Add(RiskLimit limit)
    {
        if (_limits.ContainsKey(limit.LimitId))
            throw new InvalidOperationException($"Risk limit '{limit.LimitId}' already exists.");
        _limits[limit.LimitId] = limit;
    }

    public void Update(RiskLimit limit)
    {
        if (!_limits.ContainsKey(limit.LimitId))
            throw new InvalidOperationException($"Risk limit '{limit.LimitId}' not found.");
        _limits[limit.LimitId] = limit;
    }

    public bool Remove(string limitId)
    {
        return _limits.Remove(limitId);
    }
}
