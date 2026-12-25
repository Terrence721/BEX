using BEX.Analytics.Domain;

namespace BEX.Analytics.Application.Tests;

internal sealed class InMemoryTcaRepository : ITcaRepository
{
    private readonly List<TcaRecord> _records = new();
    public void Add(TcaRecord record) => _records.Add(record);
    public IReadOnlyList<TcaRecord> GetByClient(string clientId) => _records.Where(r => r.ClientId == clientId).ToList();
    public IReadOnlyList<TcaRecord> GetByInstrument(string instrumentId) => _records.Where(r => r.InstrumentId == instrumentId).ToList();
    public IReadOnlyList<TcaRecord> GetAll() => _records.ToList();
}