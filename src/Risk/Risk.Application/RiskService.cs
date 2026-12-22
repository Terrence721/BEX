using BEX.Risk.Domain;

namespace BEX.Risk.Application;

/// <summary>
/// Implementation of risk check and risk limit operations using the risk repositories.
/// </summary>
public sealed class RiskService : IRiskService
{
    private readonly IRiskCheckRepository _riskCheckRepository;
    private readonly IRiskLimitRepository _riskLimitRepository;

    public RiskService(IRiskCheckRepository riskCheckRepository, IRiskLimitRepository riskLimitRepository)
    {
        _riskCheckRepository = riskCheckRepository;
        _riskLimitRepository = riskLimitRepository;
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
}
