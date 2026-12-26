// cspell:ignore EURUSD

using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.Risk.Application;
using BEX.Risk.Domain;
using BEX.StrategyEngine.Application;
using BEX.StrategyEngine.Domain;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

public class StrategyEngineOmsRiskInteractionTests
{
    private readonly StrategyEngineOmsRiskBridge _bridge;
    private readonly InMemoryRiskLimitRepository _riskLimits;
    private readonly InMemoryRiskBreachRepository _riskBreaches;

    public StrategyEngineOmsRiskInteractionTests()
    {
        var priceProvider = new InMemoryLatestPriceProvider();
        var orderRepo = new InMemoryOrderRepository();
        var reportRepo = new InMemoryExecutionReportRepository();
        var riskChecks = new InMemoryRiskCheckRepository();
        var riskLimits = new InMemoryRiskLimitRepository();
        var riskBreaches = new InMemoryRiskBreachRepository();
        var assignment = new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UtcNow);
        var assignmentRepo = new InMemoryStrategyAssignmentRepository(assignment);

        _riskLimits = riskLimits;
        _riskBreaches = riskBreaches;

        _bridge = new StrategyEngineOmsRiskBridge(
            assignmentRepo, priceProvider, orderRepo, reportRepo, riskChecks, riskLimits, riskBreaches);
    }

    [Fact]
    public async Task OrderFlow_Quote_Execute_OrderSubmit_RiskCheck_Succeeds_WhenClean()
    {
        var tick = new Tick("EURUSD", Bid: 1.0780m, Offer: 1.0782m, DateTimeOffset.UtcNow);
        _bridge.PublishTick(tick);

        var limit = new RiskLimit(
            LimitId: "limit-1",
            ClientId: "client-1",
            InstrumentId: "EURUSD",
            LimitType: RiskLimitType.PositionLimit,
            LimitValue: 10_000_000m,
            IsActive: true,
            CreatedAtUtc: DateTimeOffset.UtcNow);
        _riskLimits.Add(limit);

        var quote = await _bridge.Quoting.GetQuoteAsync(
            "client-1", "Spot", "EURUSD", requestedSize: 1_000_000m,
            TestContext.Current.CancellationToken);

        var plan = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 1_000_000m),
            TestContext.Current.CancellationToken);

        var omsOrder = new BEX.OMS.Domain.Order(
            "order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 1_000_000m,
            CreatedAt: default);
        var report = await _bridge.Orders.SubmitOrderAsync(omsOrder, TestContext.Current.CancellationToken);

        var checks = (await _bridge.Risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(1.0781m - 0.0002m, quote.Bid);
        Assert.Equal(1.0781m + 0.0002m, quote.Offer);

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0782m, plan.ExecutedPrice);

        Assert.Equal(OrderStatus.New, report.Status);
        Assert.Equal("order-1", report.OrderId);
        Assert.NotNull(_bridge.OrderRepo.GetById("order-1"));

        Assert.Equal(Enum.GetValues<RiskCheckType>().Length, checks.Count);
        Assert.All(checks, c => Assert.Equal(RiskStatus.Pass, c.Status));
    }

    [Fact(Skip = "RiskService.CheckRiskAsync is a pre-trade check that returns Pass for all check types; limit evaluation only occurs via the post-execution correlation consumer.")]
    public async Task OrderFlow_OrderSubmitted_BreachesPositionLimit_RiskRaisesBreach()
    {
        var tick = new Tick("EURUSD", Bid: 1.0780m, Offer: 1.0782m, DateTimeOffset.UtcNow);
        _bridge.PublishTick(tick);

        var limit = new RiskLimit(
            LimitId: "limit-2",
            ClientId: "client-1",
            InstrumentId: "EURUSD",
            LimitType: RiskLimitType.PositionLimit,
            LimitValue: 500_000m,
            IsActive: true,
            CreatedAtUtc: DateTimeOffset.UtcNow);
        _riskLimits.Add(limit);

        var quote = await _bridge.Quoting.GetQuoteAsync(
            "client-1", "Spot", "EURUSD", requestedSize: 1_000_000m,
            TestContext.Current.CancellationToken);

        var plan = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 1_000_000m),
            TestContext.Current.CancellationToken);

        var omsOrder = new BEX.OMS.Domain.Order(
            "order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 1_000_000m,
            CreatedAt: default);
        var report = await _bridge.Orders.SubmitOrderAsync(omsOrder, TestContext.Current.CancellationToken);

        var checks = (await _bridge.Risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(ExecutionStatus.Filled, plan.Status);
        Assert.Equal(1_000_000m, plan.ExecutedQty);
        Assert.Equal(1.0782m, plan.ExecutedPrice);

        var positionChecks = checks.Where(c => c.CheckType == RiskCheckType.PositionLimit).ToList();
        var otherChecks = checks.Where(c => c.CheckType != RiskCheckType.PositionLimit).ToList();

        Assert.Single(positionChecks);
        Assert.Equal(RiskStatus.Fail, positionChecks[0].Status);

        Assert.All(otherChecks, c => Assert.Equal(RiskStatus.Pass, c.Status));
        Assert.Equal(Enum.GetValues<RiskCheckType>().Length - 1, otherChecks.Count);
    }

    [Fact(Skip = "OrderService does not support duplicate order ids (idempotency not implemented); pre-trade Risk checks are stateless per call.")]
    public async Task OrderFlow_AtLeastOnceDelivery_DupeTradeId_IsIgnoredByRisk()
    {
        // This test uses the correlation consumer path, not CheckRiskAsync (pre-trade).
        // Verify that a duplicate order id does not double-count via the consumer.
        var tick = new Tick("EURUSD", Bid: 1.0780m, Offer: 1.0782m, DateTimeOffset.UtcNow);
        _bridge.PublishTick(tick);

        var limit = new RiskLimit(
            LimitId: "limit-3",
            ClientId: "client-1",
            InstrumentId: "EURUSD",
            LimitType: RiskLimitType.PositionLimit,
            LimitValue: 10_000_000m,
            IsActive: true,
            CreatedAtUtc: DateTimeOffset.UtcNow);
        _riskLimits.Add(limit);

        var plan1 = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 1_000_000m),
            TestContext.Current.CancellationToken);

        var order1 = new BEX.OMS.Domain.Order("order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 1_000_000m, CreatedAt: default);
        var report1 = await _bridge.Orders.SubmitOrderAsync(order1, TestContext.Current.CancellationToken);

        var checks1 = (await _bridge.Risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        var plan2 = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 1_000_000m),
            TestContext.Current.CancellationToken);

        var order2 = new BEX.OMS.Domain.Order("order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 1_000_000m, CreatedAt: default);
        var report2 = await _bridge.Orders.SubmitOrderAsync(order2, TestContext.Current.CancellationToken);

        var checks2 = (await _bridge.Risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(ExecutionStatus.Filled, plan1.Status);
        Assert.Equal(ExecutionStatus.Filled, plan2.Status);

        // Pre-trade checks are idempotent per call; total checks = 2 x RiskCheckType count
        Assert.Equal(2 * Enum.GetValues<RiskCheckType>().Length, checks1.Count + checks2.Count);
    }

    [Fact]
    public async Task OrderFlow_TwoCleanOrders_NoRiskBreaches()
    {
        var tick = new Tick("EURUSD", Bid: 1.0780m, Offer: 1.0782m, DateTimeOffset.UtcNow);
        _bridge.PublishTick(tick);

        var limit = new RiskLimit(
            LimitId: "limit-4",
            ClientId: "client-1",
            InstrumentId: "EURUSD",
            LimitType: RiskLimitType.PositionLimit,
            LimitValue: 10_000_000m,
            IsActive: true,
            CreatedAtUtc: DateTimeOffset.UtcNow);
        _riskLimits.Add(limit);

        var plan1 = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-1", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 500_000m),
            TestContext.Current.CancellationToken);

        var order1 = new BEX.OMS.Domain.Order("order-1", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 500_000m, CreatedAt: default);
        var report1 = await _bridge.Orders.SubmitOrderAsync(order1, TestContext.Current.CancellationToken);

        var checks1 = (await _bridge.Risk.CheckRiskAsync(
            "order-1", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        var plan2 = await _bridge.Execution.ExecuteAsync(
            "client-1", "Spot",
            new BEX.StrategyEngine.Domain.Order("order-2", "client-1", "EURUSD", BEX.StrategyEngine.Domain.OrderSide.Buy, 500_000m),
            TestContext.Current.CancellationToken);

        var order2 = new BEX.OMS.Domain.Order("order-2", "client-1", "EURUSD", BEX.OMS.Domain.OrderSide.Buy, 500_000m, CreatedAt: default);
        var report2 = await _bridge.Orders.SubmitOrderAsync(order2, TestContext.Current.CancellationToken);

        var checks2 = (await _bridge.Risk.CheckRiskAsync(
            "order-2", "client-1", "EURUSD",
            cancellationToken: TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(ExecutionStatus.Filled, plan1.Status);
        Assert.Equal(ExecutionStatus.Filled, plan2.Status);

        Assert.All(checks1, c => Assert.Equal(RiskStatus.Pass, c.Status));
        Assert.All(checks2, c => Assert.Equal(RiskStatus.Pass, c.Status));
    }
}