// cspell:ignore EURUSD GBPUSD

using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.OMS.Infrastructure.Repositories;

namespace BEX.OMS.Application.Tests;

public sealed class ClientServiceTests
{
    [Fact]
    public async Task OnboardClient_ValidInput_CreatesAndStoresClient()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        // Act
        var client = await service.OnboardClientAsync(
            "CLIENT-001", "Acme Corp", ClientType.Corporate,
            "US", "12-3456789", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("CLIENT-001", client.ClientId);
        Assert.Equal("Acme Corp", client.Name);
        Assert.Equal(ClientType.Corporate, client.Type);
        Assert.Equal("US", client.CountryCode);
        Assert.Equal("12-3456789", client.TaxId);
        Assert.True(client.IsActive);
        Assert.Equal(DateTimeOffset.UtcNow.Date, client.OnboardedAt?.Date);

        // Verify repository stored the client
        var stored = repo.GetById("CLIENT-001");
        Assert.NotNull(stored);
        Assert.Equal("CLIENT-001", stored.ClientId);
    }

    [Fact]
    public async Task OnboardClient_DuplicateClientId_Throws()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        await service.OnboardClientAsync(
            "CLIENT-001", "Acme Corp", ClientType.Corporate,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.OnboardClientAsync(
                "CLIENT-001", "Other Name", ClientType.Retail,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("already exists", ex.Message);
    }

    [Fact]
    public async Task GetClient_ExistingClient_ReturnsClient()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        await service.OnboardClientAsync(
            "CLIENT-001", "Acme Corp", ClientType.Corporate,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var client = await service.GetClientAsync("CLIENT-001", TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(client);
        Assert.Equal("CLIENT-001", client.ClientId);
        Assert.Equal("Acme Corp", client.Name);
    }

    [Fact]
    public async Task GetClient_NonExistentClient_ReturnsNull()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        // Act
        var client = await service.GetClientAsync("DOES-NOT-EXIST", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(client);
    }

    [Fact]
    public async Task UpdateClient_ExistingClient_UpdatesProvidedFieldsOnly()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        await service.OnboardClientAsync(
            "CLIENT-001", "Acme Corp", ClientType.Corporate,
            "US", "12-3456789", cancellationToken: TestContext.Current.CancellationToken);

        // Act - update only name and type
        var updated = await service.UpdateClientAsync(
            "CLIENT-001",
            name: "Acme Corporation",
            type: ClientType.Institutional,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Acme Corporation", updated.Name);
        Assert.Equal(ClientType.Institutional, updated.Type);
        Assert.Equal("US", updated.CountryCode); // unchanged
        Assert.Equal("12-3456789", updated.TaxId); // unchanged
        Assert.True(updated.IsActive); // unchanged

        // Verify repository reflects the update
        var stored = await service.GetClientAsync("CLIENT-001", TestContext.Current.CancellationToken);
        Assert.NotNull(stored);
        Assert.Equal("Acme Corporation", stored.Name);
        Assert.Equal(ClientType.Institutional, stored.Type);
    }

    [Fact]
    public async Task UpdateClient_NonExistentClient_Throws()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateClientAsync(
                "DOES-NOT-EXIST", name: "New Name",
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("not found", ex.Message);
    }

    [Fact]
    public async Task GetClientsByType_ReturnsMatchingClients()
    {
        // Arrange
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        await service.OnboardClientAsync("C1", "Alpha Fund", ClientType.Institutional, cancellationToken: TestContext.Current.CancellationToken);
        await service.OnboardClientAsync("C2", "Beta Corp", ClientType.Corporate, cancellationToken: TestContext.Current.CancellationToken);
        await service.OnboardClientAsync("C3", "Gamma LLC", ClientType.Institutional, cancellationToken: TestContext.Current.CancellationToken);
        await service.OnboardClientAsync("C4", "Delta Trader", ClientType.Retail, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var institutional = await service.GetClientsByTypeAsync(ClientType.Institutional, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, institutional.Count());
        Assert.All(institutional, c => Assert.Equal(ClientType.Institutional, c.Type));
        Assert.Contains(institutional, c => c.ClientId == "C1");
        Assert.Contains(institutional, c => c.ClientId == "C3");
    }
}
