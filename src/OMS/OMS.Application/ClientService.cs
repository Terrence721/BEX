using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Implementation of client onboarding and management operations.
/// </summary>
public sealed class ClientService : IClientService
{
    private readonly IClientRepository _clientRepository;

    public ClientService(IClientRepository clientRepository)
    {
        _clientRepository = clientRepository;
    }

    public Task<Client> OnboardClientAsync(string clientId, string name, ClientType type,
        string? countryCode = null, string? taxId = null,
        CancellationToken cancellationToken = default)
    {
        if (_clientRepository.GetById(clientId) is not null)
            throw new InvalidOperationException($"Client '{clientId}' already exists.");

        var client = new Client(clientId, name, type, countryCode, taxId);
        _clientRepository.Add(client);

        return Task.FromResult(client);
    }

    public Task<Client?> GetClientAsync(string clientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_clientRepository.GetById(clientId));

    public Task<Client> UpdateClientAsync(string clientId, string? name = null, ClientType? type = null,
        string? countryCode = null, string? taxId = null, bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var client = _clientRepository.GetById(clientId)
            ?? throw new InvalidOperationException($"Client '{clientId}' not found.");

        var updated = client with
        {
            Name = name ?? client.Name,
            Type = type ?? client.Type,
            CountryCode = countryCode ?? client.CountryCode,
            TaxId = taxId ?? client.TaxId,
            IsActive = isActive ?? client.IsActive
        };

        _clientRepository.Update(updated);
        return Task.FromResult(updated);
    }

    public Task<IEnumerable<Client>> GetClientsByTypeAsync(ClientType type,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_clientRepository.GetByType(type));
}
