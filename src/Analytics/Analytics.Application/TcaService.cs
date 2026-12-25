namespace BEX.Analytics.Application;

using BEX.Analytics.Domain;

public sealed class TcaService : ITcaService
{
    private readonly ITcaRepository _repo;
    private readonly ITcaEventPublisher? _tcaEventPublisher;

    public TcaService(ITcaRepository repo, ITcaEventPublisher? tcaEventPublisher = null)
    {
        _repo = repo;
        _tcaEventPublisher = tcaEventPublisher;
    }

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
        // The record's identity fields double as the BigQuery grain (TCA queries key
        // off client + instrument); null/blank ones would poison the streamed table.
        if (string.IsNullOrWhiteSpace(tradeId))
            throw new InvalidOperationException("A tradeId is required to record a TCA event.");
        if (string.IsNullOrWhiteSpace(orderId))
            throw new InvalidOperationException("An orderId is required to record a TCA event.");
        if (string.IsNullOrWhiteSpace(clientId))
            throw new InvalidOperationException("A clientId is required to record a TCA event.");
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new InvalidOperationException("An instrumentId is required to record a TCA event.");

        var record = new TcaRecord(tradeId, orderId, clientId, instrumentId, arrivalPrice, executionPrice, quantity, commission, DateTimeOffset.UtcNow);
        _repo.Add(record);
        Publish(record);
        return Task.FromResult(record);
    }

    public Task<TcaSummary> SummarizeByClientAsync(string clientId, CancellationToken ct = default)
        => Task.FromResult(BuildSummary(clientId, _repo.GetByClient(clientId)));

    public Task<TcaSummary> SummarizeByInstrumentAsync(string instrumentId, CancellationToken ct = default)
        => Task.FromResult(BuildSummary(instrumentId, _repo.GetByInstrument(instrumentId)));

    public Task<IReadOnlyList<TcaRecord>> GetByClientAsync(string clientId, CancellationToken ct = default)
        => Task.FromResult(_repo.GetByClient(clientId));

    /// <summary>
    /// Streams a recorded TCA event into the analytics backbone (Phase 6.4). The
    /// publisher is optional — when the service is constructed without one (the
    /// pre-6.4 shape) nothing is emitted.
    /// </summary>
    private void Publish(TcaRecord record) => _tcaEventPublisher?.Publish(TcaEvent.From(record));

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