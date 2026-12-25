using BEX.OMS.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// In-memory implementation of IClientRepository (stands in for the SQL-backed OMS store).
/// </summary>
public sealed class InMemoryClientRepository : IClientRepository
{
    private readonly Dictionary<string, Client> _clients = new(StringComparer.OrdinalIgnoreCase);

    public Client? GetById(string clientId) =>
        _clients.TryGetValue(clientId, out var client) ? client : null;

    public void Add(Client client)
    {
        if (_clients.ContainsKey(client.ClientId))
            throw new InvalidOperationException($"Client '{client.ClientId}' already exists.");
        _clients[client.ClientId] = client;
    }

    public void Update(Client client)
    {
        if (!_clients.ContainsKey(client.ClientId))
            throw new InvalidOperationException($"Client '{client.ClientId}' not found.");
        _clients[client.ClientId] = client;
    }

    public IEnumerable<Client> GetByType(ClientType type) =>
        _clients.Values.Where(c => c.Type == type);
}
