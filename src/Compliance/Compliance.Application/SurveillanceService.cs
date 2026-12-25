namespace BEX.Compliance.Application;

using BEX.Compliance.Domain;

/// <summary>
/// Implementation of compliance/surveillance operations using the surveillance repository.
/// </summary>
public sealed class SurveillanceService : ISurveillanceService
{
    private readonly ISurveillanceRepository _surveillanceRepository;
    private readonly ISurveillanceAlertPublisher? _alertPublisher;

    public SurveillanceService(ISurveillanceRepository surveillanceRepository,
        ISurveillanceAlertPublisher? alertPublisher = null)
    {
        _surveillanceRepository = surveillanceRepository;
        _alertPublisher = alertPublisher;
    }

    public Task<SurveillanceAlert> RecordAlertAsync(
        string orderId,
        string clientId,
        string instrumentId,
        string ruleId,
        string checkType,
        SurveillanceSeverity severity,
        string reason,
        decimal limitValue,
        decimal actualValue,
        CancellationToken cancellationToken = default)
    {
        var alert = new SurveillanceAlert(
            Guid.NewGuid().ToString("N"),
            orderId,
            clientId,
            instrumentId,
            ruleId,
            checkType,
            severity,
            reason,
            limitValue,
            actualValue,
            DateTimeOffset.UtcNow);

        _surveillanceRepository.Add(alert);

        // Publish Critical-alert event for cross-context obligation (Settlement hold).
        // Only Critical severity raises a settlement block; Warning does not.
        if (severity == SurveillanceSeverity.Critical && _alertPublisher is not null)
        {
            _alertPublisher.Publish(ComplianceAlertEvent.From(alert));
        }

        return Task.FromResult(alert);
    }

    public Task<IEnumerable<SurveillanceAlert>> GetAlertsByClientAsync(
        string clientId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_surveillanceRepository.GetByClientId(clientId));
    }

    public Task<IEnumerable<SurveillanceAlert>> GetAlertsBySeverityAsync(
        SurveillanceSeverity severity,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_surveillanceRepository.GetBySeverity(severity));
    }

    public Task<IEnumerable<SurveillanceAlert>> GetAlertsByCheckTypeAsync(
        string checkType,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_surveillanceRepository.GetByCheckType(checkType));
    }

    public Task<IEnumerable<SurveillanceAlert>> GetUnacknowledgedAlertsAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_surveillanceRepository.GetUnacknowledged());
    }

    public Task<bool> AcknowledgeAlertAsync(
        string alertId,
        CancellationToken cancellationToken = default)
    {
        // Look up the alert before acknowledging so we can publish a release
        // event if it was Critical (cross-context obligation).
        var alert = _surveillanceRepository.GetBySeverity(SurveillanceSeverity.Critical)
            .FirstOrDefault(a => string.Equals(a.AlertId, alertId, StringComparison.OrdinalIgnoreCase));

        var acknowledged = _surveillanceRepository.Acknowledge(alertId);

        if (acknowledged && alert is not null)
        {
            // Publish release event so the Settlement hold clears.
            var releaseAlert = alert with { IsAcknowledged = true };
            _alertPublisher?.Publish(ComplianceAlertEvent.From(releaseAlert));
        }

        return Task.FromResult(acknowledged);
    }
}
