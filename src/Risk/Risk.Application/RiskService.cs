using BEX.Risk.Domain;

namespace BEX.Risk.Application;

/// <summary>
/// Implementation of risk check and risk limit operations using the risk repositories.
/// </summary>
public sealed class RiskService : IRiskService
{
    private readonly IRiskCheckRepository _riskCheckRepository;
    private readonly IRiskLimitRepository _riskLimitRepository;
    private readonly IRiskBreachRepository _riskBreachRepository;

    public RiskService(IRiskCheckRepository riskCheckRepository, IRiskLimitRepository riskLimitRepository,
        IRiskBreachRepository riskBreachRepository)
    {
        _riskCheckRepository = riskCheckRepository;
        _riskLimitRepository = riskLimitRepository;
        _riskBreachRepository = riskBreachRepository;
    }

    public Task<IEnumerable<RiskCheck>> CheckRiskAsync(string orderId, string clientId, string instrumentId,
        RiskCheckType? checkType = null, CancellationToken cancellationToken = default)
    {
        var checks = new List<RiskCheck>();

        foreach (var type in Enum.GetValues<RiskCheckType>())
        {
            if (checkType.HasValue && type != checkType.Value)
            {
                continue;
            }

            var check = new RiskCheck(
                Guid.NewGuid().ToString("N"),
                orderId,
                clientId,
                instrumentId,
                type,
                RiskStatus.Pass,
                null,
                DateTimeOffset.UtcNow);

            _riskCheckRepository.Add(check);
            checks.Add(check);
        }

        return Task.FromResult<IEnumerable<RiskCheck>>(checks);
    }

    public Task<IEnumerable<RiskCheck>> GetRiskChecksByOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskCheckRepository.GetByOrderId(orderId));
    }

    public Task<IEnumerable<RiskCheck>> GetRiskChecksByClientAsync(string clientId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskCheckRepository.GetByClientId(clientId));
    }

    public Task<IEnumerable<RiskCheck>> GetRiskChecksByStatusAsync(RiskStatus status, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskCheckRepository.GetByStatus(status));
    }

    public Task<IEnumerable<RiskLimit>> GetActiveRiskLimitsAsync(string clientId, string? instrumentId = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskLimitRepository.GetActiveByClientId(clientId, instrumentId));
    }

    public Task<RiskLimit> SetRiskLimitAsync(RiskLimit limit, CancellationToken cancellationToken = default)
    {
        var existing = _riskLimitRepository.GetById(limit.LimitId);
        if (existing is not null)
        {
            _riskLimitRepository.Update(limit with { CreatedAt = existing.CreatedAt });
        }
        else
        {
            _riskLimitRepository.Add(limit);
        }

        return Task.FromResult(limit);
    }

    public Task<bool> RemoveRiskLimitAsync(string limitId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskLimitRepository.Remove(limitId));
    }

    public Task<BaselIIICapital> CalculateCapitalAsync(string clientId, decimal exposureAtDefault,
        decimal riskWeight, CancellationToken cancellationToken = default)
    {
        var capital = new BaselIIICapital(clientId, exposureAtDefault, riskWeight, DateTimeOffset.UtcNow);
        return Task.FromResult(capital);
    }

    public Task<IEnumerable<RiskBreach>> GetRiskBreachesByClientAsync(string clientId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskBreachRepository.GetByClientId(clientId));
    }

    public Task<IEnumerable<RiskBreach>> GetRiskBreachesBySeverityAsync(RiskSeverity severity,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskBreachRepository.GetBySeverity(severity));
    }

    public Task<IEnumerable<RiskBreach>> GetUnacknowledgedRiskBreachesAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskBreachRepository.GetUnacknowledged());
    }

    public Task<bool> AcknowledgeRiskBreachAsync(string breachId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_riskBreachRepository.Acknowledge(breachId));
    }
}
