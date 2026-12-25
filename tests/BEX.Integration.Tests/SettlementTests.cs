// cspell:ignore EURUSD nostro Unheld

using BEX.Settlement.Application;
using BEX.Settlement.Domain;
using BEX.Settlement.Infrastructure;
using BEX.Settlement.Infrastructure.Publishers;

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 7.2 tie-in: post-trade settlement instruction lifecycle,
/// driven through SettlementService against the in-memory settlement store.
/// </summary>
public class SettlementTests
{
    private static SettlementService BuildService(
        out InMemorySettlementRepository repo,
        out InMemorySettlementEventPublisher publisher)
    {
        repo = new InMemorySettlementRepository();
        publisher = new InMemorySettlementEventPublisher();
        return new SettlementService(repo, publisher);
    }

    private static Task<SettlementInstruction> CreateInstructionAsync(
        SettlementService service,
        string tradeId = "trade-1",
        string clientId = "client-1",
        DateTimeOffset? settlementDateUtc = null) =>
        service.CreateInstructionAsync(
            tradeId,
            "order-1",
            clientId,
            "EURUSD",
            "Buy",
            1.0850m,
            1_000_000m,
            "CLS-BANK-A",
            "SSI-001",
            SettlementMethod.Cls,
            settlementDateUtc,
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task CreateInstruction_DefaultsToSpotSettlementDate_AndStartsPending()
    {
        var service = BuildService(out _, out var publisher);

        var before = DateTimeOffset.UtcNow;
        var instruction = await CreateInstructionAsync(service);
        var after = DateTimeOffset.UtcNow;

        Assert.NotNull(instruction.SettlementId);
        Assert.Equal("trade-1", instruction.TradeId);
        Assert.Equal(SettlementStatus.Pending, instruction.Status);
        Assert.Equal(1_085_000m, instruction.Notional);
        Assert.Equal(
            SettlementCalendar.SpotSettlementDate(instruction.TradeDateUtc),
            instruction.SettlementDateUtc);
        Assert.NotEqual(DayOfWeek.Saturday, instruction.SettlementDateUtc.DayOfWeek);
        Assert.NotEqual(DayOfWeek.Sunday, instruction.SettlementDateUtc.DayOfWeek);
        Assert.InRange(instruction.CreatedAt, before, after);
        Assert.False(instruction.IsFinal);
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task Lifecycle_Pending_Confirmed_Settled_PublishesEvent()
    {
        var service = BuildService(out _, out var publisher);

        var instruction = await CreateInstructionAsync(service);

        // Settle before confirm is rejected
        Assert.False(await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));

        var confirmed = await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.True(confirmed);

        var afterConfirm = await service.GetByIdAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.NotNull(afterConfirm);
        Assert.Equal(SettlementStatus.Confirmed, afterConfirm.Status);
        Assert.NotNull(afterConfirm.ConfirmedAtUtc);
        Assert.Empty(publisher.Published);

        // Confirm is not repeatable once confirmed
        Assert.False(await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));

        var settled = await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.True(settled);

        var afterSettle = await service.GetByIdAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.NotNull(afterSettle);
        Assert.Equal(SettlementStatus.Settled, afterSettle.Status);
        Assert.NotNull(afterSettle.SettledAtUtc);
        Assert.True(afterSettle.IsFinal);

        var published = Assert.Single(publisher.Published);
        Assert.Equal(SettlementStatus.Settled.ToString(), published.Status);
        Assert.Equal(instruction.SettlementId, published.SettlementId);
        Assert.Equal("trade-1", published.TradeId);
        Assert.Equal(1_085_000m, published.Notional);
        Assert.Equal(afterSettle.SettledAtUtc, published.SettledAtUtc);
        Assert.Null(published.FailureReason);

        // Settled is terminal
        Assert.False(await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task Fail_FromPending_PublishesFailureEvent_AndIsTerminal()
    {
        var service = BuildService(out _, out var publisher);

        var instruction = await CreateInstructionAsync(service);

        var failed = await service.FailAsync(
            instruction.SettlementId,
            "Insufficient nostro balance",
            TestContext.Current.CancellationToken);
        Assert.True(failed);

        var afterFail = await service.GetByIdAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.NotNull(afterFail);
        Assert.Equal(SettlementStatus.Failed, afterFail.Status);
        Assert.Equal("Insufficient nostro balance", afterFail.FailureReason);
        Assert.True(afterFail.IsFinal);

        var published = Assert.Single(publisher.Published);
        Assert.Equal(SettlementStatus.Failed.ToString(), published.Status);
        Assert.Equal("Insufficient nostro balance", published.FailureReason);
        Assert.Null(published.SettledAtUtc);

        // Failed is terminal: cannot confirm, settle, or fail again
        Assert.False(await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.False(await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.False(await service.FailAsync(instruction.SettlementId, "again", TestContext.Current.CancellationToken));
        Assert.Single(publisher.Published);
    }

    [Fact]
    public async Task Queries_FilterByClientTradeStatusAndPending()
    {
        var service = BuildService(out _, out _);

        var a = await CreateInstructionAsync(service, tradeId: "trade-a", clientId: "client-1");
        var b = await CreateInstructionAsync(service, tradeId: "trade-b", clientId: "client-1");
        var c = await CreateInstructionAsync(service, tradeId: "trade-c", clientId: "client-2");

        await service.ConfirmAsync(b.SettlementId, TestContext.Current.CancellationToken);
        await service.FailAsync(c.SettlementId, "SSI mismatch", TestContext.Current.CancellationToken);

        var byClient = (await service.GetByClientAsync("client-1", TestContext.Current.CancellationToken)).ToList();
        Assert.Equal(2, byClient.Count);
        Assert.Contains(byClient, i => i.SettlementId == a.SettlementId);
        Assert.Contains(byClient, i => i.SettlementId == b.SettlementId);

        var byTrade = (await service.GetByTradeAsync("trade-a", TestContext.Current.CancellationToken)).ToList();
        Assert.Single(byTrade);
        Assert.Equal(a.SettlementId, byTrade.Single().SettlementId);

        var confirmed = (await service.GetByStatusAsync(SettlementStatus.Confirmed, TestContext.Current.CancellationToken)).ToList();
        Assert.Single(confirmed);
        Assert.Equal(b.SettlementId, confirmed.Single().SettlementId);

        var pending = (await service.GetPendingAsync(TestContext.Current.CancellationToken)).ToList();
        Assert.Equal(2, pending.Count);
        Assert.Contains(pending, i => i.SettlementId == a.SettlementId);
        Assert.Contains(pending, i => i.SettlementId == b.SettlementId);
        Assert.DoesNotContain(pending, i => i.SettlementId == c.SettlementId);
    }

    [Fact]
    public async Task UnknownInstruction_OperationsReturnFalseOrNull()
    {
        var service = BuildService(out _, out _);

        Assert.Null(await service.GetByIdAsync("missing", TestContext.Current.CancellationToken));
        Assert.False(await service.ConfirmAsync("missing", TestContext.Current.CancellationToken));
        Assert.False(await service.SettleAsync("missing", TestContext.Current.CancellationToken));
        Assert.False(await service.FailAsync("missing", "reason", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExplicitSettlementDate_IsPreserved()
    {
        var explicitDate = new DateTimeOffset(2026, 2, 2, 0, 0, 0, TimeSpan.Zero);
        var service = BuildService(out _, out _);

        var instruction = await CreateInstructionAsync(service, settlementDateUtc: explicitDate);

        Assert.Equal(explicitDate, instruction.SettlementDateUtc);
    }

    // ---- cross-context settlement hold obligation ----

    [Fact]
    public async Task HeldClient_TransitionsThrowWithHoldReason()
    {
        var repo = new InMemorySettlementRepository();
        var publisher = new InMemorySettlementEventPublisher();
        var gate = new InMemorySettlementHoldGate();
        gate.MarkHeld("client-held");
        var service = new SettlementService(repo, publisher, gate);

        var instruction = await CreateInstructionAsync(service, clientId: "client-held");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.FailAsync(instruction.SettlementId, "attempt while held", TestContext.Current.CancellationToken));

        // State untouched: still Pending, nothing published
        var after = await service.GetByIdAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.Equal(SettlementStatus.Pending, after!.Status);
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task HeldClient_ReleaseAllowsTransitions()
    {
        var repo = new InMemorySettlementRepository();
        var publisher = new InMemorySettlementEventPublisher();
        var gate = new InMemorySettlementHoldGate();
        gate.MarkHeld("client-held");
        var service = new SettlementService(repo, publisher, gate);

        var instruction = await CreateInstructionAsync(service, clientId: "client-held");
        gate.MarkReleased("client-held");

        Assert.True(await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.True(await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        var after = await service.GetByIdAsync(instruction.SettlementId, TestContext.Current.CancellationToken);
        Assert.Equal(SettlementStatus.Settled, after!.Status);
    }

    [Fact]
    public async Task UnheldClient_TransitionsUnaffectedByGate()
    {
        var gate = new InMemorySettlementHoldGate();
        var service = new SettlementService(new InMemorySettlementRepository(), new InMemorySettlementEventPublisher(), gate);

        var instruction = await CreateInstructionAsync(service, clientId: "client-free");

        Assert.True(await service.ConfirmAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
        Assert.True(await service.SettleAsync(instruction.SettlementId, TestContext.Current.CancellationToken));
    }
}
