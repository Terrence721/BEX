using System.Collections.Concurrent;
using BEX.OMS.Domain;

namespace BEX.OMS.Infrastructure.Repositories;

/// <summary>
/// In-memory implementation of IClientRepository (stands in for SQL-backed persistence).
/// Thread-safe: registered as a singleton, so it is shared across all OMS requests.
/// </summary>
public class InMemoryClientRepository : IClientRepository
{
    private readonly ConcurrentDictionary<string, Client> _clients = new(StringComparer.OrdinalIgnoreCase);

    public Client? GetById(string clientId) =>
        _clients.TryGetValue(clientId, out var client) ? client : null;

    public void Add(Client client)
    {
        if (!_clients.TryAdd(client.ClientId, client))
            throw new InvalidOperationException($"Client '{client.ClientId}' already exists.");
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
