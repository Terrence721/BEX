using BEX.OMS.Domain;

namespace BEX.OMS.Application;

/// <summary>
/// Application service for client onboarding and management.
/// Implements Phase 5.1 Client Onboarding & Corporate Type.
/// </summary>
public interface IClientService
{
    /// <summary>
    /// Onboards a new client.
    /// </summary>
    Task<Client> OnboardClientAsync(string clientId, string name, ClientType type,
        string? countryCode = null, string? taxId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a client by ID.
    /// </summary>
    Task<Client?> GetClientAsync(string clientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing client's details.
    /// </summary>
    Task<Client> UpdateClientAsync(string clientId, string? name = null, ClientType? type = null,
        string? countryCode = null, string? taxId = null, bool? isActive = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all clients of a given type.
    /// </summary>
    Task<IEnumerable<Client>> GetClientsByTypeAsync(ClientType type,
        CancellationToken cancellationToken = default);
}
