using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.Integration.Tests.InMemory;
using BEX.Risk.Application;
using BEX.Risk.Domain;
using BEX.StrategyEngine.Application;
using BEX.StrategyEngine.Domain;

// cspell:ignore EURUSD twap

namespace BEX.Integration.Tests;

/// <summary>
/// Drives the full order flow in-process (no Apigee, no live Cloud SQL — the in-memory
/// repository doubles stand in for the SQL stores): StrategyEngine quote, then OMS order
/// submission and execution, then a Risk pre-trade check and persistence assertions.
/// </summary>
public class OrderFlowTests
{
    [Fact]
    public async Task OrderFlow_Quote_Submit_Risk_Persist_ProducesAConsistentOrderLifecycle()
    {
        // --- StrategyEngine side: seed a client's assignment + a live price feed ---
        var priceProvider = new InMemoryLatestPriceProvider();
        var marketData = new MarketDataService(priceProvider);
        await marketData.ProcessTickAsync(
            new Tick("EURUSD", Bid: 1.0780m, Offer: 1.0782m, DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        var assignment = new StrategyAssignment("client-1", "Spot", "twap-1", "1.0", DateTimeOffset.UtcNow);
        var assignmentRepo = new InMemoryStrategyAssignmentRepository(assignment);

        var quotingRegistry = new Dictionary<string, Func<IQuotingStrategy>>
        {
            ["twap-1"] = () => new MarketMakingStrategy("twap-1", "1.0", spread: 0.0004m, priceProvider)
        };
        var quotingFactory = new QuotingStrategyFactory(assignmentRepo, quotingRegistry);
        var quoting = new QuotingService(quotingFactory);

        var executionRegistry = new Dictionary<string, Func<IExecutionStrategy>>
        {
            ["twap-1"] = () => new TwapExecutionStrategy("twap-1", "1.0", priceProvider)
        };
        var executionFactory = new ExecutionStrategyFactory(assignmentRepo, executionRegistry);
        var execution = new ExecutionService(executionFactory);

        // --- OMS side: order + execution report persistence ---
        var orderRepo = new InMemoryOrderRepository();
        var reportRepo = new InMemoryExecutionReportRepository();
        var orders = new OrderService(orderRepo, reportRepo);

        // --- Risk side: pre-trade checks ---
        var riskChecks = new InMemoryRiskCheckRepository();
        var riskLimits = new InMemoryRiskLimitRepository();
        var riskBreaches = new InMemoryRiskBreachRepository();
        var risk = new RiskService(riskChecks, riskLimits, riskBreaches);

        // 1. The strategy engine quotes a two-sided price around the mid.
        //    mid = (1.0780 + 1.0782) / 2 = 1.0781; halfSpread = 0.0004 / 2 = 0.0002.
        var quote = await quoting.GetQuoteAsync(
            "client-1", "Spot", "EURUSD", requestedSize: 1_000_000m,
            TestContext.Current.CancellationToken);
        Assert.Equal("EURUSD", quote.InstrumentId);
        Assert.Equal(1.0781m - 0.0002m, quote.Bid);
        Assert.Equal(1.0781m + 0.0002m, quote.Offer);

        // 2. The strategy engine executes the order against the live tick.
        var plan = await execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order(
                "order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 1_000_000m),
            TestContext.Current.CancellationToken);
        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0782m, plan.ExecutedPrice); // buy fills against the offer
        Assert.Null(plan.RejectionReason);

        // 3. The OMS records the order and emits a New execution report.
        var omsOrder = new BEX.OMS.Domain.Order("order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 1_000_000m, CreatedAt: default);
        var report = await orders.SubmitOrderAsync(omsOrder, TestContext.Current.CancellationToken);
        Assert.Equal(OrderStatus.New, report.Status);
        Assert.Equal("order-1", report.OrderId);
        Assert.NotNull(orderRepo.GetById("order-1"));
        Assert.Same(report, reportRepo.GetLatestByOrderId("order-1"));

        // 4. The OMS lists the order as open (New is an open status).
        var open = (await orders.GetOpenOrdersByClientAsync(
            "client-1", TestContext.Current.CancellationToken)).ToList();
        Assert.Single(open);
        Assert.Equal(OrderStatus.New, open[0].Status);

        // 5. A pre-trade risk check runs for the order across all check types, and persists.
        var checks = (await risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();
        Assert.Equal(Enum.GetValues<RiskCheckType>().Length, checks.Count);
        Assert.All(checks, c => Assert.Equal(RiskStatus.Pass, c.Status));
        Assert.Equal(checks.Count, riskChecks.GetByOrderId("order-1").Count());

        // 6. Cancelling the open order persists a Cancelled report and removes it from open.
        var cancel = await orders.CancelOrderAsync(
            "order-1", TestContext.Current.CancellationToken);
        Assert.Equal(OrderStatus.Cancelled, cancel.Status);
        Assert.Empty(await orders.GetOpenOrdersByClientAsync(
            "client-1", TestContext.Current.CancellationToken));
        Assert.Equal(OrderStatus.Cancelled, orderRepo.GetById("order-1")!.Status);
    }

    [Fact]
    public async Task SubmitOrder_ForAUnknownInstrument_HasNoQuoteToQuote()
    {
        // Without a tick the price provider has nothing to quote from — the quote step
        // fails fast rather than silently quoting a stale/absent price.
        var priceProvider = new InMemoryLatestPriceProvider();
        var marketData = new MarketDataService(priceProvider);

        var assignmentRepo = new InMemoryStrategyAssignmentRepository(
            new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UtcNow));
        var quotingRegistry = new Dictionary<string, Func<IQuotingStrategy>>
        {
            ["mm-1"] = () => new MarketMakingStrategy("mm-1", "1.0", spread: 0.0002m, priceProvider)
        };
        var quoting = new QuotingService(new QuotingStrategyFactory(assignmentRepo, quotingRegistry));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            quoting.GetQuoteAsync(
                "client-1", "Spot", "EURUSD", requestedSize: 100_000m,
                TestContext.Current.CancellationToken));
    }
}
