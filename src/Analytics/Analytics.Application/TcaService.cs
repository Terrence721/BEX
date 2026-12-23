namespace BEX.Analytics.Application;

using BEX.Analytics.Domain;

public sealed class TcaService : ITcaService
{
    private readonly ITcaRepository _repo;

    public TcaService(ITcaRepository repo) => _repo = repo;

    public Task<TcaRecord> RecordAsync(
        string tradeId,
        string orderId,
        string clientId,
        string instrumentId,
        decimal arrivalPrice,
        decimal executionPrice,
        decimal quantity,
        decimal commission,
        CancellationToken ct = default)
    {
        var record = new TcaRecord(tradeId, orderId, clientId, instrumentId, arrivalPrice, executionPrice, quantity, commission, DateTimeOffset.UtcNow);
        _repo.Add(record);
        return Task.FromResult(record);
    }

    public Task<TcaSummary> SummarizeByClientAsync(string clientId, CancellationToken ct = default)
        => Task.FromResult(BuildSummary(clientId, _repo.GetByClient(clientId)));

    public Task<TcaSummary> SummarizeByInstrumentAsync(string instrumentId, CancellationToken ct = default)
        => Task.FromResult(BuildSummary(instrumentId, _repo.GetByInstrument(instrumentId)));

    public Task<IReadOnlyList<TcaRecord>> GetByClientAsync(string clientId, CancellationToken ct = default)
        => Task.FromResult(_repo.GetByClient(clientId));

    private static TcaSummary BuildSummary(string key, IReadOnlyList<TcaRecord> records)
    {
        if (records.Count == 0)
            return new TcaSummary(key, 0, 0m, 0m, 0m, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        decimal totalSlippageBps = records.Sum(r => r.SlippageBps);
        decimal totalIs = records.Sum(r => r.ImplementationShortfall);
        decimal totalCommission = records.Sum(r => r.Commission);

        return new TcaSummary(
            key,
            records.Count,
            totalSlippageBps / records.Count,
            totalIs,
            totalCommission,
            records.Min(r => r.ExecutedAt),
            records.Max(r => r.ExecutedAt));
    }
}