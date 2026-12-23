namespace BEX.Compliance.Application;

using BEX.Compliance.Domain;

/// <summary>
/// Implementation of compliance/surveillance operations using the surveillance repository.
/// </summary>
public sealed class SurveillanceService : ISurveillanceService
{
    private readonly ISurveillanceRepository _surveillanceRepository;

    public SurveillanceService(ISurveillanceRepository surveillanceRepository)
    {
        _surveillanceRepository = surveillanceRepository;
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
        return Task.FromResult(_surveillanceRepository.Acknowledge(alertId));
    }
}
