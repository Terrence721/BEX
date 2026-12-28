// cspell:ignore EURUSD GBPUSD

using BEX.Settlement.Domain;

namespace BEX.Settlement.Application.Tests;

/// <summary>
/// Unit tests for <see cref="SettlementService"/>: instruction creation (T+2
/// default settlement date), retrieval, and the Pending → Confirmed → Settled
/// state machine with the failure path, hold-gate rejection and terminal-state
/// event publishing.
/// </summary>
public sealed class SettlementServiceTests
{
    private static async Task<SettlementInstruction> CreateAsync(
        ISettlementService service,
        TestSettlementRepository repo,
        SettlementStatus status = SettlementStatus.Pending,
        string clientId = "client-1")
    {
        var created = await service.CreateInstructionAsync(
            "trade-1", "ord-1", clientId, "EURUSD", "Buy", 1.10m, 100_000m,
            "counterparty-b", "SSI-1", SettlementMethod.Cls,
            null, TestContext.Current.CancellationToken);

        // The service records the instruction as Pending; overwrite its status in
        // the store so the test can start from any lifecycle state.
        var instruction = created with { Status = status };
        repo.Replace(instruction);
        return instruction;
    }

    [Fact]
    public async Task CreateInstruction_DefaultSettlementDate_IsTPlusTwo()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);

        // Act
        var instruction = await service.CreateInstructionAsync(
            "trade-1", "ord-1", "client-1", "EURUSD", "Buy", 1.10m, 100_000m,
            "counterparty-b", "SSI-1", SettlementMethod.Cls,
            null, TestContext.Current.CancellationToken);

        // Assert — the T+2 calendar is applied to the recorded trade date.
        var expected = SettlementCalendar.SpotSettlementDate(instruction.TradeDateUtc);
        Assert.Equal(expected, instruction.SettlementDateUtc);
        Assert.Equal(SettlementStatus.Pending, instruction.Status);
        Assert.Equal(110_000m, instruction.Notional);
        Assert.False(instruction.IsFinal);
        Assert.Single(repo.All);
    }

    [Fact]
    public async Task CreateInstruction_ExplicitSettlementDate_IsHonored()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var explicitDate = DateTimeOffset.UtcNow.AddDays(90);

        // Act
        var instruction = await service.CreateInstructionAsync(
            "trade-1", "ord-1", "client-1", "EURUSD", "Buy", 1.10m, 100_000m,
            "counterparty-b", "SSI-1", SettlementMethod.Correspondent,
            explicitDate, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(explicitDate, instruction.SettlementDateUtc);
        Assert.Equal(SettlementMethod.Correspondent, instruction.Method);
    }

    [Fact]
    public async Task Retrieve_ByIdClientTradeStatus_AllFilterCorrectly()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var a = await service.CreateInstructionAsync("trade-1", "ord-1", "client-1", "EURUSD", "Buy", 1.10m, 100_000m, "cp", "SSI-1", SettlementMethod.Cls, null, TestContext.Current.CancellationToken);
        var b = await service.CreateInstructionAsync("trade-2", "ord-2", "client-2", "GBPUSD", "Sell", 2.00m, 10_000m, "cp", "SSI-2", SettlementMethod.Cls, null, TestContext.Current.CancellationToken);

        // Act & Assert
        Assert.Same(a, await service.GetByIdAsync(a.SettlementId, TestContext.Current.CancellationToken));
        Assert.Null(await service.GetByIdAsync("missing", TestContext.Current.CancellationToken));

        Assert.Single(await service.GetByClientAsync("client-1", TestContext.Current.CancellationToken));
        Assert.Single(await service.GetByTradeAsync("trade-2", TestContext.Current.CancellationToken));

        Assert.Equal(2, (await service.GetPendingAsync(TestContext.Current.CancellationToken)).Count());
    }

    [Fact]
    public async Task Confirm_PendingInstruction_MovesToConfirmedAndStamps()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Pending);

        // Act
        var confirmed = await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(confirmed);
        var stored = repo.GetById(instruction.SettlementId)!;
        Assert.Equal(SettlementStatus.Confirmed, stored.Status);
        Assert.NotNull(stored.ConfirmedAtUtc);
        Assert.Null(stored.SettledAtUtc);
    }

    [Fact]
    public async Task Confirm_NonPendingInstruction_ReturnsFalse()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Confirmed);

        // Act
        var confirmed = await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(confirmed);
        Assert.Equal(SettlementStatus.Confirmed, repo.GetById(instruction.SettlementId)!.Status);
    }

    [Fact]
    public async Task Confirm_UnknownId_ReturnsFalse()
    {
        // Arrange
        var service = new SettlementService(new TestSettlementRepository());

        // Act
        var confirmed = await service.ConfirmAsync("missing", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(confirmed);
    }

    [Fact]
    public async Task Settle_ConfirmedInstruction_MovesToSettledAndPublishes()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var publisher = new RecordingSettlementPublisher();
        var service = new SettlementService(repo, publisher);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Confirmed);

        // Act
        var settled = await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(settled);
        var stored = repo.GetById(instruction.SettlementId)!;
        Assert.Equal(SettlementStatus.Settled, stored.Status);
        Assert.NotNull(stored.SettledAtUtc);
        Assert.True(stored.IsFinal);
        Assert.Single(publisher.Events);
        Assert.Equal("Settled", publisher.Events[0].Status);
    }

    [Fact]
    public async Task Settle_NonConfirmedInstruction_ReturnsFalseWithoutPublishing()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var publisher = new RecordingSettlementPublisher();
        var service = new SettlementService(repo, publisher);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Pending);

        // Act
        var settled = await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken);

        // Assert — you cannot settle from Pending.
        Assert.False(settled);
        Assert.Empty(publisher.Events);
        Assert.Equal(SettlementStatus.Pending, repo.GetById(instruction.SettlementId)!.Status);
    }

    [Fact]
    public async Task Fail_PendingInstruction_MovesToFailedAndPublishes()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var publisher = new RecordingSettlementPublisher();
        var service = new SettlementService(repo, publisher);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Pending);

        // Act
        var failed = await service.FailAsync(instruction.SettlementId, "counterparty rejected", TestContext.Current.CancellationToken);

        // Assert
        Assert.True(failed);
        var stored = repo.GetById(instruction.SettlementId)!;
        Assert.Equal(SettlementStatus.Failed, stored.Status);
        Assert.Equal("counterparty rejected", stored.FailureReason);
        Assert.True(stored.IsFinal);
        Assert.Single(publisher.Events);
        Assert.Equal("Failed", publisher.Events[0].Status);
        Assert.Equal("counterparty rejected", publisher.Events[0].FailureReason);
    }

    [Fact]
    public async Task Fail_FinalInstruction_ReturnsFalse()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Settled);

        // Act
        var failed = await service.FailAsync(instruction.SettlementId, "too late", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(failed);
        Assert.Equal(SettlementStatus.Settled, repo.GetById(instruction.SettlementId)!.Status);
    }

    [Fact]
    public async Task Confirm_HeldClient_Throws()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var holdGate = new TestHoldGate();
        var service = new SettlementService(repo, null, holdGate);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Pending);
        holdGate.MarkHeld(instruction.ClientId);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.Contains(instruction.ClientId, ex.Message);
        Assert.Equal(SettlementStatus.Pending, repo.GetById(instruction.SettlementId)!.Status);
    }

    [Fact]
    public async Task Settle_HeldClient_Throws()
    {
        // Arrange
        var repo = new TestSettlementRepository();
        var holdGate = new TestHoldGate();
        var service = new SettlementService(repo, null, holdGate);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Confirmed);
        holdGate.MarkHeld(instruction.ClientId);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Fail_ReleasedClient_Succeeds()
    {
        // Arrange — a client that was held, then released, may fail a settlement.
        var repo = new TestSettlementRepository();
        var publisher = new RecordingSettlementPublisher();
        var holdGate = new TestHoldGate();
        var service = new SettlementService(repo, publisher, holdGate);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Pending);
        holdGate.MarkHeld(instruction.ClientId);
        holdGate.MarkReleased(instruction.ClientId);

        // Act
        var failed = await service.FailAsync(instruction.SettlementId, "reason", TestContext.Current.CancellationToken);

        // Assert
        Assert.True(failed);
        Assert.Equal(SettlementStatus.Failed, repo.GetById(instruction.SettlementId)!.Status);
    }

    [Fact]
    public async Task Settle_NoPublisher_DoesNotThrow()
    {
        // Arrange — the publisher port is optional; settling without one is a no-op publish.
        var repo = new TestSettlementRepository();
        var service = new SettlementService(repo);
        var instruction = await CreateAsync(service, repo, SettlementStatus.Confirmed);

        // Act
        var settled = await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(settled);
        Assert.Equal(SettlementStatus.Settled, repo.GetById(instruction.SettlementId)!.Status);
    }

    // ---- fakes ----

    private sealed class TestSettlementRepository : ISettlementRepository
    {
        private readonly Dictionary<string, SettlementInstruction> _items = new(StringComparer.OrdinalIgnoreCase);

        public void Add(SettlementInstruction instruction)
        {
            if (!_items.TryAdd(instruction.SettlementId, instruction))
                throw new InvalidOperationException($"Settlement '{instruction.SettlementId}' already exists.");
        }

        public SettlementInstruction? GetById(string settlementId) => _items.GetValueOrDefault(settlementId);

        public IEnumerable<SettlementInstruction> GetByClientId(string clientId) =>
            _items.Values.Where(i => string.Equals(i.ClientId, clientId, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<SettlementInstruction> GetByTradeId(string tradeId) =>
            _items.Values.Where(i => string.Equals(i.TradeId, tradeId, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<SettlementInstruction> GetByStatus(SettlementStatus status) =>
            _items.Values.Where(i => i.Status == status);

        public IEnumerable<SettlementInstruction> GetPending() =>
            _items.Values.Where(i => !i.IsFinal);

        public bool Update(SettlementInstruction instruction)
        {
            if (!_items.TryGetValue(instruction.SettlementId, out _))
                return false;
            _items[instruction.SettlementId] = instruction;
            return true;
        }

        public void Replace(SettlementInstruction instruction) => _items[instruction.SettlementId] = instruction;

        public IReadOnlyCollection<SettlementInstruction> All => _items.Values;
    }

    private sealed class RecordingSettlementPublisher : ISettlementEventPublisher
    {
        public List<SettlementEvent> Events { get; } = [];

        public void Publish(SettlementEvent settlementEvent) => Events.Add(settlementEvent);
    }

    private sealed class TestHoldGate : ISettlementHoldGate
    {
        private readonly HashSet<string> _held = new(StringComparer.OrdinalIgnoreCase);

        public void MarkHeld(string clientId) => _held.Add(clientId);
        public void MarkReleased(string clientId) => _held.Remove(clientId);
        public bool IsHeld(string clientId) => _held.Contains(clientId);
    }
}
