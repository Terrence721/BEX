// cspell:ignore EURUSD GBPUSD CLIENT-001 ORD-001 LIM-001

using BEX.Risk.Application;
using BEX.Risk.Domain;
using BEX.Risk.Infrastructure.Repositories;

namespace BEX.Risk.Application.Tests;

public sealed class RiskServiceTests
{
    [Fact]
    public async Task CheckRiskAsync_ValidInput_CreatesAndStoresChecks()
    {
        // Arrange
        var repo = new InMemoryRiskCheckRepository();
        var service = new RiskService(repo, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        // Act
        var checks = await service.CheckRiskAsync(
            "ORD-001", "CLIENT-001", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var checksList = checks.ToList();
        Assert.Equal(4, checksList.Count); // one per RiskCheckType
        Assert.All(checksList, c =>
        {
            Assert.Equal("ORD-001", c.OrderId);
            Assert.Equal("CLIENT-001", c.ClientId);
            Assert.Equal("EURUSD", c.InstrumentId);
            Assert.Equal(RiskStatus.Pass, c.Status);
            Assert.Null(c.BreachReason);
        });
        Assert.Contains(checksList, c => c.CheckType == RiskCheckType.CreditLimit);
        Assert.Contains(checksList, c => c.CheckType == RiskCheckType.MaxOrderSize);
        Assert.Contains(checksList, c => c.CheckType == RiskCheckType.PositionLimit);
        Assert.Contains(checksList, c => c.CheckType == RiskCheckType.KillSwitch);

        // Verify repository stored the checks
        Assert.Equal(4, repo.GetByOrderId("ORD-001").Count());
    }

    [Fact]
    public async Task CheckRiskAsync_WithCheckTypeFilter_RunsOnlyThatCheckType()
    {
        // Arrange
        var repo = new InMemoryRiskCheckRepository();
        var service = new RiskService(repo, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        // Act
        var checks = await service.CheckRiskAsync(
            "ORD-002", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize,
            TestContext.Current.CancellationToken);

        // Assert
        var checksList = checks.ToList();
        Assert.Single(checksList);
        Assert.Equal(RiskCheckType.MaxOrderSize, checksList[0].CheckType);
        Assert.Single(repo.GetByOrderId("ORD-002"));
    }

    [Fact]
    public async Task GetRiskChecksByOrder_ReturnsMatchingChecks()
    {
        // Arrange
        var repo = new InMemoryRiskCheckRepository();
        var service = new RiskService(repo, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        await service.CheckRiskAsync("ORD-001", "CLIENT-001", "EURUSD", cancellationToken: TestContext.Current.CancellationToken);
        await service.CheckRiskAsync("ORD-002", "CLIENT-002", "GBPUSD", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var orderChecks = await service.GetRiskChecksByOrderAsync("ORD-001", TestContext.Current.CancellationToken);

        // Assert - materialize to avoid deferred enumeration pitfalls
        var orderChecksList = orderChecks.ToList();
        Assert.Equal(4, orderChecksList.Count);
        Assert.All(orderChecksList, c => Assert.Equal("ORD-001", c.OrderId));
    }

    [Fact]
    public async Task GetRiskChecksByClient_ReturnsMatchingChecks()
    {
        // Arrange
        var repo = new InMemoryRiskCheckRepository();
        var service = new RiskService(repo, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        await service.CheckRiskAsync("ORD-001", "CLIENT-001", "EURUSD", cancellationToken: TestContext.Current.CancellationToken);
        await service.CheckRiskAsync("ORD-002", "CLIENT-002", "GBPUSD", cancellationToken: TestContext.Current.CancellationToken);
        await service.CheckRiskAsync("ORD-003", "CLIENT-001", "EURUSD", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var clientChecks = await service.GetRiskChecksByClientAsync("CLIENT-001", TestContext.Current.CancellationToken);

        // Assert
        var clientChecksList = clientChecks.ToList();
        Assert.Equal(8, clientChecksList.Count);
        Assert.All(clientChecksList, c => Assert.Equal("CLIENT-001", c.ClientId));
    }

    [Fact]
    public async Task GetRiskChecksByStatus_ReturnsMatchingStatus()
    {
        // Arrange
        var repo = new InMemoryRiskCheckRepository();
        var service = new RiskService(repo, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        // All checks pass by default
        await service.CheckRiskAsync("ORD-001", "CLIENT-001", "EURUSD", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var passChecks = await service.GetRiskChecksByStatusAsync(RiskStatus.Pass, TestContext.Current.CancellationToken);
        var failChecks = await service.GetRiskChecksByStatusAsync(RiskStatus.Fail, TestContext.Current.CancellationToken);

        // Assert
        var passChecksList = passChecks.ToList();
        var failChecksList = failChecks.ToList();
        Assert.Equal(4, passChecksList.Count);
        Assert.Empty(failChecksList);
        Assert.All(passChecksList, c => Assert.Equal(RiskStatus.Pass, c.Status));
    }

    [Fact]
    public async Task SetRiskLimit_NewLimit_CreatesAndStoresLimit()
    {
        // Arrange
        var limitRepo = new InMemoryRiskLimitRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), limitRepo, new InMemoryRiskBreachRepository());

        var limit = new RiskLimit(
            "LIM-001", "CLIENT-001", "EURUSD",
            RiskLimitType.MaxOrderSize, 100000m, true, default);

        // Act
        var result = await service.SetRiskLimitAsync(limit, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("LIM-001", result.LimitId);
        Assert.Equal(100000m, result.LimitValue);
        Assert.True(result.IsActive);

        var stored = limitRepo.GetById("LIM-001");
        Assert.NotNull(stored);
        Assert.Equal("LIM-001", stored.LimitId);
    }

    [Fact]
    public async Task SetRiskLimit_ExistingLimit_UpdatesAndPreservesCreatedAt()
    {
        // Arrange
        var limitRepo = new InMemoryRiskLimitRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), limitRepo, new InMemoryRiskBreachRepository());

        var created = DateTimeOffset.UtcNow.AddDays(-1);
        var original = new RiskLimit(
            "LIM-001", "CLIENT-001", "EURUSD",
            RiskLimitType.MaxOrderSize, 100000m, true, created);

        await service.SetRiskLimitAsync(original, TestContext.Current.CancellationToken);

        // Act - update the limit value and instrument
        var updated = await service.SetRiskLimitAsync(
            original with { LimitValue = 200000m, InstrumentId = "GBPUSD" },
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200000m, updated.LimitValue);
        Assert.Equal("GBPUSD", updated.InstrumentId);
        Assert.Equal(created.Date, updated.CreatedAt.Date); // original CreatedAt preserved

        var stored = limitRepo.GetById("LIM-001");
        Assert.NotNull(stored);
        Assert.Equal(200000m, stored.LimitValue);
        Assert.Equal(created.Date, stored.CreatedAt.Date);
    }

    [Fact]
    public async Task GetActiveRiskLimits_ByClient_ReturnsOnlyActiveLimits()
    {
        // Arrange
        var limitRepo = new InMemoryRiskLimitRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), limitRepo, new InMemoryRiskBreachRepository());

        await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-001", "CLIENT-001", "EURUSD", RiskLimitType.CreditLimit, 1000000m, true, default), TestContext.Current.CancellationToken);
        await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-002", "CLIENT-001", "GBPUSD", RiskLimitType.MaxOrderSize, 100000m, true, default), TestContext.Current.CancellationToken);
        await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-003", "CLIENT-001", "EURUSD", RiskLimitType.PositionLimit, 500000m, false, default), TestContext.Current.CancellationToken);
        await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-004", "CLIENT-002", "EURUSD", RiskLimitType.CreditLimit, 1000000m, true, default), TestContext.Current.CancellationToken);

        // Act
        var active = await service.GetActiveRiskLimitsAsync("CLIENT-001", cancellationToken: TestContext.Current.CancellationToken);
        var activeEur = await service.GetActiveRiskLimitsAsync("CLIENT-001", "EURUSD", TestContext.Current.CancellationToken);

        // Assert
        var activeList = active.ToList();
        var activeEurList = activeEur.ToList();
        Assert.Equal(2, activeList.Count);
        Assert.All(activeList, l => Assert.True(l.IsActive));
        Assert.All(activeList, l => Assert.Equal("CLIENT-001", l.ClientId));

        Assert.Single(activeEurList);
        Assert.Equal("LIM-001", activeEurList[0].LimitId);
    }

    [Fact]
    public async Task RemoveRiskLimit_ExistingLimit_ReturnsTrue()
    {
        // Arrange
        var limitRepo = new InMemoryRiskLimitRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), limitRepo, new InMemoryRiskBreachRepository());

        await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-001", "CLIENT-001", null, RiskLimitType.CreditLimit, 1000000m, true, default), TestContext.Current.CancellationToken);

        // Act
        var result = await service.RemoveRiskLimitAsync("LIM-001", TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result);
        Assert.Null(limitRepo.GetById("LIM-001"));
    }

    [Fact]
    public async Task RemoveRiskLimit_NonExistentLimit_ReturnsFalse()
    {
        // Arrange
        var limitRepo = new InMemoryRiskLimitRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), limitRepo, new InMemoryRiskBreachRepository());

        // Act
        var result = await service.RemoveRiskLimitAsync("DOES-NOT-EXIST", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task CalculateCapitalAsync_ReturnsCorrectRequiredCapital()
    {
        // Arrange
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        // Act
        var capital = await service.CalculateCapitalAsync(
            "CLIENT-001", 1000000m, 1m, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("CLIENT-001", capital.ClientId);
        Assert.Equal(1000000m, capital.ExposureAtDefault);
        Assert.Equal(1m, capital.RiskWeight);
        Assert.Equal(1000000m, capital.RiskWeightedAssets);
        Assert.Equal(80000m, capital.RequiredCapital); // 1,000,000 * 1.0 * 0.08
        Assert.Equal(BaselIIICapital.MinimumCapitalRatio, 0.08m);
    }

    [Fact]
    public async Task CalculateCapitalAsync_SovereignRiskWeight_ZeroCapital()
    {
        // Arrange
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository());

        // Act
        var capital = await service.CalculateCapitalAsync(
            "CLIENT-001", 5000000m, 0m, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0m, capital.RiskWeightedAssets);
        Assert.Equal(0m, capital.RequiredCapital);
    }

    [Fact]
    public async Task GetRiskBreachesByClient_ReturnsMatchingBreaches()
    {
        // Arrange
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), breachRepo);

        breachRepo.Add(new RiskBreach(
            "BR-001", "ORD-001", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "Order size exceeds limit",
            100000m, 150000m, default));
        breachRepo.Add(new RiskBreach(
            "BR-002", "ORD-002", "CLIENT-002", "GBPUSD",
            RiskCheckType.PositionLimit, RiskSeverity.Warning, "Position approaching limit",
            500000m, 450000m, default));
        breachRepo.Add(new RiskBreach(
            "BR-003", "ORD-003", "CLIENT-001", "EURUSD",
            RiskCheckType.CreditLimit, RiskSeverity.Critical, "Credit limit breached",
            1000000m, 1200000m, default));

        // Act
        var clientBreaches = await service.GetRiskBreachesByClientAsync("CLIENT-001", TestContext.Current.CancellationToken);

        // Assert
        var clientBreachesList = clientBreaches.ToList();
        Assert.Equal(2, clientBreachesList.Count);
        Assert.All(clientBreachesList, b => Assert.Equal("CLIENT-001", b.ClientId));
        Assert.Contains(clientBreachesList, b => b.BreachId == "BR-001");
        Assert.Contains(clientBreachesList, b => b.BreachId == "BR-003");
    }

    [Fact]
    public async Task GetRiskBreachesBySeverity_ReturnsMatchingSeverity()
    {
        // Arrange
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), breachRepo);

        breachRepo.Add(new RiskBreach(
            "BR-001", "ORD-001", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "Critical breach",
            100000m, 150000m, default));
        breachRepo.Add(new RiskBreach(
            "BR-002", "ORD-002", "CLIENT-002", "GBPUSD",
            RiskCheckType.PositionLimit, RiskSeverity.Warning, "Warning breach",
            500000m, 450000m, default));

        // Act
        var critical = await service.GetRiskBreachesBySeverityAsync(RiskSeverity.Critical, TestContext.Current.CancellationToken);
        var warning = await service.GetRiskBreachesBySeverityAsync(RiskSeverity.Warning, TestContext.Current.CancellationToken);

        // Assert
        var criticalList = critical.ToList();
        var warningList = warning.ToList();
        Assert.Single(criticalList);
        Assert.Single(warningList);
        Assert.Equal(RiskSeverity.Critical, criticalList[0].Severity);
        Assert.Equal(RiskSeverity.Warning, warningList[0].Severity);
    }

    [Fact]
    public async Task GetUnacknowledgedRiskBreaches_ReturnsOnlyUnacknowledged()
    {
        // Arrange
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), breachRepo);

        breachRepo.Add(new RiskBreach(
            "BR-001", "ORD-001", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "Unacknowledged breach",
            100000m, 150000m, default));
        breachRepo.Add(new RiskBreach(
            "BR-002", "ORD-002", "CLIENT-001", "GBPUSD",
            RiskCheckType.PositionLimit, RiskSeverity.Warning, "Acknowledged breach",
            500000m, 450000m, default) with { IsAcknowledged = true });

        // Act
        var unacknowledged = await service.GetUnacknowledgedRiskBreachesAsync(TestContext.Current.CancellationToken);

        // Assert
        var unacknowledgedList = unacknowledged.ToList();
        Assert.Single(unacknowledgedList);
        Assert.Equal("BR-001", unacknowledgedList[0].BreachId);
        Assert.False(unacknowledgedList[0].IsAcknowledged);
    }

    [Fact]
    public async Task AcknowledgeRiskBreach_ExistingBreach_SetsAcknowledged()
    {
        // Arrange
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), breachRepo);

        breachRepo.Add(new RiskBreach(
            "BR-001", "ORD-001", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "To be acknowledged",
            100000m, 150000m, default));

        // Act
        var result = await service.AcknowledgeRiskBreachAsync("BR-001", TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result);

        var unacknowledged = await service.GetUnacknowledgedRiskBreachesAsync(TestContext.Current.CancellationToken);
        Assert.Empty(unacknowledged);

        var clientBreaches = await service.GetRiskBreachesByClientAsync("CLIENT-001", TestContext.Current.CancellationToken);
        var clientBreachesList = clientBreaches.ToList();
        Assert.Single(clientBreachesList);
        Assert.True(clientBreachesList[0].IsAcknowledged);
    }

    [Fact]
    public async Task AcknowledgeRiskBreach_NonExistentBreach_ReturnsFalse()
    {
        // Arrange
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(new InMemoryRiskCheckRepository(), new InMemoryRiskLimitRepository(), breachRepo);

        // Act
        var result = await service.AcknowledgeRiskBreachAsync("DOES-NOT-EXIST", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ServiceRepositoryIntegration_CompleteLifecycle()
    {
        // Arrange
        var checkRepo = new InMemoryRiskCheckRepository();
        var limitRepo = new InMemoryRiskLimitRepository();
        var breachRepo = new InMemoryRiskBreachRepository();
        var service = new RiskService(checkRepo, limitRepo, breachRepo);

        // Act - Complete lifecycle
        var checks = await service.CheckRiskAsync(
            "ORD-001", "CLIENT-001", "EURUSD", cancellationToken: TestContext.Current.CancellationToken);

        // Materialize immediately: repository queries return deferred IEnumerable,
        // and subsequent mutations may change state between call and enumeration.
        var checksByOrder = (await service.GetRiskChecksByOrderAsync("ORD-001", TestContext.Current.CancellationToken)).ToList();
        var checksByClient = (await service.GetRiskChecksByClientAsync("CLIENT-001", TestContext.Current.CancellationToken)).ToList();
        var checksByStatus = (await service.GetRiskChecksByStatusAsync(RiskStatus.Pass, TestContext.Current.CancellationToken)).ToList();

        var limit = await service.SetRiskLimitAsync(new RiskLimit(
            "LIM-001", "CLIENT-001", "EURUSD", RiskLimitType.MaxOrderSize, 100000m, true, default),
            TestContext.Current.CancellationToken);

        var activeLimits = (await service.GetActiveRiskLimitsAsync("CLIENT-001", cancellationToken: TestContext.Current.CancellationToken)).ToList();

        breachRepo.Add(new RiskBreach(
            "BR-001", "ORD-001", "CLIENT-001", "EURUSD",
            RiskCheckType.MaxOrderSize, RiskSeverity.Critical, "Breach detected",
            100000m, 150000m, default));

        var breachesByClient = (await service.GetRiskBreachesByClientAsync("CLIENT-001", TestContext.Current.CancellationToken)).ToList();
        var breachesBySeverity = (await service.GetRiskBreachesBySeverityAsync(RiskSeverity.Critical, TestContext.Current.CancellationToken)).ToList();
        var unacknowledged = (await service.GetUnacknowledgedRiskBreachesAsync(TestContext.Current.CancellationToken)).ToList();

        var ackResult = await service.AcknowledgeRiskBreachAsync("BR-001", TestContext.Current.CancellationToken);
        var stillUnacknowledged = (await service.GetUnacknowledgedRiskBreachesAsync(TestContext.Current.CancellationToken)).ToList();

        var removed = await service.RemoveRiskLimitAsync("LIM-001", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(4, checks.Count());
        Assert.Equal(4, checksByOrder.Count);
        Assert.Equal(4, checksByClient.Count);
        Assert.Equal(4, checksByStatus.Count);
        Assert.Equal("LIM-001", limit.LimitId);
        Assert.Single(activeLimits);
        Assert.Single(breachesByClient);
        Assert.Single(breachesBySeverity);
        Assert.Single(unacknowledged);
        Assert.True(ackResult);
        Assert.Empty(stillUnacknowledged);
        Assert.True(removed);
    }
}
