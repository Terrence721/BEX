namespace BEX.Analytics.Application;

using BEX.Analytics.Domain;

public interface ITcaService
{
    Task<TcaRecord> RecordAsync(
        string tradeId,
        string orderId,
        string clientId,
        string instrumentId,
        decimal arrivalPrice,
        decimal executionPrice,
        decimal quantity,
        decimal commission,
        CancellationToken ct = default);

    Task<TcaSummary> SummarizeByClientAsync(string clientId, CancellationToken ct = default);
    Task<TcaSummary> SummarizeByInstrumentAsync(string instrumentId, CancellationToken ct = default);
    Task<IReadOnlyList<TcaRecord>> GetByClientAsync(string clientId, CancellationToken ct = default);
}