using BEX.Compliance.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory implementation of ISurveillanceRepository (stands in for the SQL store).
/// </summary>
public sealed class InMemorySurveillanceRepository : ISurveillanceRepository
{
    private readonly Dictionary<string, SurveillanceAlert> _alerts = new(StringComparer.OrdinalIgnoreCase);

    public void Add(SurveillanceAlert alert)
    {
        if (_alerts.ContainsKey(alert.AlertId))
            throw new InvalidOperationException($"Surveillance alert '{alert.AlertId}' already exists.");
        _alerts[alert.AlertId] = alert;
    }

    public IEnumerable<SurveillanceAlert> GetByClientId(string clientId) =>
        _alerts.Values.Where(a => string.Equals(a.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<SurveillanceAlert> GetBySeverity(SurveillanceSeverity severity) =>
        _alerts.Values.Where(a => a.Severity == severity);

    public IEnumerable<SurveillanceAlert> GetByCheckType(string checkType) =>
        _alerts.Values.Where(a => string.Equals(a.CheckType, checkType, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<SurveillanceAlert> GetUnacknowledged() =>
        _alerts.Values.Where(a => !a.IsAcknowledged);

    public bool Acknowledge(string alertId)
    {
        if (!_alerts.TryGetValue(alertId, out var alert))
            return false;

        _alerts[alertId] = alert with { IsAcknowledged = true };
        return true;
    }
}
