using BEX.Risk.Domain;

namespace BEX.Risk.Infrastructure.Repositories;

/// <summary>
/// In-memory implementation of IRiskBreachRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemoryRiskBreachRepository : IRiskBreachRepository
{
    private readonly Dictionary<string, RiskBreach> _breaches = new(StringComparer.OrdinalIgnoreCase);

    public void Add(RiskBreach breach)
    {
        if (_breaches.ContainsKey(breach.BreachId))
            throw new InvalidOperationException($"Risk breach '{breach.BreachId}' already exists.");
        _breaches[breach.BreachId] = breach;
    }

    public IEnumerable<RiskBreach> GetByClientId(string clientId) =>
        _breaches.Values.Where(b => string.Equals(b.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<RiskBreach> GetBySeverity(RiskSeverity severity) =>
        _breaches.Values.Where(b => b.Severity == severity);

    public IEnumerable<RiskBreach> GetUnacknowledged() =>
        _breaches.Values.Where(b => !b.IsAcknowledged);

    public bool Acknowledge(string breachId)
    {
        if (!_breaches.TryGetValue(breachId, out var breach))
            return false;

        _breaches[breachId] = breach with { IsAcknowledged = true };
        return true;
    }
}
