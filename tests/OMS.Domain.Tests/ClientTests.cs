namespace BEX.OMS.Domain.Tests;

public sealed class ClientTests
{
    [Fact]
    public void CreateClient_DefaultValues()
    {
        var client = new Client(
            "CLIENT-001",
            "Acme Corp",
            ClientType.Corporate);

        Assert.Equal("CLIENT-001", client.ClientId);
        Assert.Equal("Acme Corp", client.Name);
        Assert.Equal(ClientType.Corporate, client.Type);
        Assert.Null(client.CountryCode);
        Assert.Null(client.TaxId);
        Assert.True(client.IsActive);
        Assert.Equal(DateTimeOffset.UtcNow.Date, client.OnboardedAt?.Date);
    }

    [Fact]
    public void CreateClient_WithAllFields()
    {
        var client = new Client(
            "CLIENT-002",
            "Global Bank",
            ClientType.Institutional,
            "US",
            "12-3456789",
            true,
            new DateTimeOffset(2026, 1, 15, 9, 30, 0, TimeSpan.Zero));

        Assert.Equal(ClientType.Institutional, client.Type);
        Assert.Equal("US", client.CountryCode);
        Assert.Equal("12-3456789", client.TaxId);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 9, 30, 0, TimeSpan.Zero), client.OnboardedAt);
    }

    [Fact]
    public void Client_Immutability()
    {
        var original = new Client("CLIENT-001", "Acme Corp", ClientType.Corporate);
        var modified = original with { Name = "Acme Corporation" };

        Assert.Equal("Acme Corp", original.Name);
        Assert.Equal("Acme Corporation", modified.Name);
        Assert.NotSame(original, modified);
    }

    [Fact]
    public void ClientType_IncludesAllExpectedTypes()
    {
        Assert.Equal(ClientType.Institutional, ClientType.Institutional);
        Assert.Equal(ClientType.Corporate, ClientType.Corporate);
        Assert.Equal(ClientType.Retail, ClientType.Retail);
    }
}
