using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.OMS.Infrastructure.Repositories;
using BEX.Integration.Tests.InMemory;
using Xunit;

namespace BEX.Integration.Tests;

/// <summary>
/// Client onboarding + tier classification (Phase 5.1). The OMS models a partner's tier as
/// a regulatory ClientType (Institutional / Corporate / Retail) on the Client record; quota
/// enforcement at the edge is the Apigee Bronze/Silver/Gold rate-limit tier, which is
/// driven by this same client classification. Exercises onboarding, dedup, update, and
/// type-scoped listing against the in-memory client store.
/// </summary>
public class ClientOnboardingTests
{
    [Fact]
    public async Task OnboardClient_StampsOnboardedAtAndPersistsTheType()
    {
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);

        var client = await service.OnboardClientAsync("client-1", "Acme Treasury", ClientType.Corporate,
            countryCode: "US", taxId: "US-TAX-1",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("client-1", client.ClientId);
        Assert.Equal(ClientType.Corporate, client.Type);
        Assert.NotNull(client.OnboardedAt);
        Assert.True(client.IsActive);
        Assert.Same(client, repo.GetById("client-1"));
    }

    [Fact]
    public async Task OnboardClient_WhenClientAlreadyExists_Throws()
    {
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);
        await service.OnboardClientAsync("client-1", "Acme", ClientType.Corporate,
            cancellationToken: TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.OnboardClientAsync("client-1", "Duplicate", ClientType.Corporate,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("client-1", ex.Message);
    }

    [Fact]
    public async Task UpdateClient_PreservesUnsuppliedFieldsAndTier()
    {
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);
        await service.OnboardClientAsync("client-1", "Acme", ClientType.Institutional,
            countryCode: "US", cancellationToken: TestContext.Current.CancellationToken);

        var updated = await service.UpdateClientAsync("client-1", isActive: false,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(updated.IsActive);
        Assert.Equal("Acme", updated.Name);
        Assert.Equal(ClientType.Institutional, updated.Type);
        Assert.Equal("US", updated.CountryCode);
    }

    [Fact]
    public async Task GetClientsByType_ReturnsOnlyTheRequestedTier()
    {
        var repo = new InMemoryClientRepository();
        var service = new ClientService(repo);
        await service.OnboardClientAsync("c-inst", "Institutional Desk", ClientType.Institutional,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.OnboardClientAsync("c-corp", "Corporate Treasury", ClientType.Corporate,
            cancellationToken: TestContext.Current.CancellationToken);
        await service.OnboardClientAsync("c-retail", "Retail Trader", ClientType.Retail,
            cancellationToken: TestContext.Current.CancellationToken);

        var corp = (await service.GetClientsByTypeAsync(ClientType.Corporate,
            TestContext.Current.CancellationToken)).ToList();

        Assert.Single(corp);
        Assert.Equal("c-corp", corp[0].ClientId);

        var inst = (await service.GetClientsByTypeAsync(ClientType.Institutional,
            TestContext.Current.CancellationToken)).ToList();
        Assert.Single(inst);
        Assert.Equal("c-inst", inst[0].ClientId);
    }
}
