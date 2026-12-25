using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.Risk.Application;
using BEX.Risk.Domain;
using BEX.StrategyEngine.Application;
using BEX.StrategyEngine.Domain;

namespace BEX.Integration.Tests.InMemory;

public sealed class StrategyEngineOmsRiskBridge
{
    private readonly IQuotingService _quoting;
    private readonly IExecutionService _execution;
    private readonly IOrderService _orders;
    private readonly IExecutionReportService _reports;
    private readonly IRiskService _risk;
    private readonly HashSet<string> _correlatedTradeIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Tick> _ticks = new();
    private readonly List<BEX.StrategyEngine.Domain.Order> _strategyOrders = new();
    private readonly List<BEX.OMS.Domain.Order> _omsOrders = new();
    private readonly List<BEX.OMS.Domain.ExecutionReport> _executionReports = new();

    public StrategyEngineOmsRiskBridge(
        InMemoryStrategyAssignmentRepository assignmentRepo,
        InMemoryLatestPriceProvider priceProvider,
        InMemoryOrderRepository orderRepo,
        InMemoryExecutionReportRepository reportRepo,
        InMemoryRiskCheckRepository riskChecks,
        InMemoryRiskLimitRepository riskLimits,
        InMemoryRiskBreachRepository riskBreaches)
    {
        var quotingRegistry = new Dictionary<string, Func<IQuotingStrategy>>();
        var quotingFactory = new QuotingStrategyFactory(assignmentRepo, quotingRegistry);
        _quoting = new QuotingService(quotingFactory);

        var executionRegistry = new Dictionary<string, Func<IExecutionStrategy>>();
        var executionFactory = new ExecutionStrategyFactory(assignmentRepo, executionRegistry);
        _execution = new ExecutionService(executionFactory);

        _orders = new OrderService(orderRepo, reportRepo);
        _reports = new ExecutionReportService(reportRepo);
        _risk = new RiskService(riskChecks, riskLimits, riskBreaches);

        Ticks = _ticks;
        StrategyOrders = _strategyOrders;
        OmsOrders = _omsOrders;
        ExecutionReports = _executionReports;
        RiskChecks = riskChecks;
        RiskLimits = riskLimits;
        RiskBreaches = riskBreaches;
        PriceProvider = priceProvider;
        AssignmentRepo = assignmentRepo;
        OrderRepo = orderRepo;
        ReportRepo = reportRepo;

        quotingRegistry["mm-1"] = () => new MarketMakingStrategy("mm-1", "1.0", spread: 0.0004m, priceProvider);
        // cspell:ignore twap
        quotingRegistry["twap-1"] = () => new MarketMakingStrategy("twap-1", "1.0", spread: 0.0002m, priceProvider);
        executionRegistry["mm-1"] = () => new TwapExecutionStrategy("mm-1", "1.0", priceProvider);
        executionRegistry["twap-1"] = () => new TwapExecutionStrategy("twap-1", "1.0", priceProvider);
    }

    public IQuotingService Quoting => _quoting;
    public IExecutionService Execution => _execution;
    public IOrderService Orders => _orders;
    public IExecutionReportService Reports => _reports;
    public IRiskService Risk => _risk;

    public IReadOnlyList<Tick> Ticks { get; }
    public IReadOnlyList<BEX.StrategyEngine.Domain.Order> StrategyOrders { get; }
    public IReadOnlyList<BEX.OMS.Domain.Order> OmsOrders { get; }
    public IReadOnlyList<BEX.OMS.Domain.ExecutionReport> ExecutionReports { get; }
    public InMemoryRiskCheckRepository RiskChecks { get; }
    public InMemoryRiskLimitRepository RiskLimits { get; }
    public InMemoryRiskBreachRepository RiskBreaches { get; }
    public InMemoryLatestPriceProvider PriceProvider { get; }
    public InMemoryStrategyAssignmentRepository AssignmentRepo { get; }
    public InMemoryOrderRepository OrderRepo { get; }
    public InMemoryExecutionReportRepository ReportRepo { get; }

    public void PublishTick(Tick tick)
    {
        _ticks.Add(tick);
        PriceProvider.OnMarketDataUpdate(tick);
    }

    public void PublishStrategyOrder(BEX.StrategyEngine.Domain.Order order) => _strategyOrders.Add(order);
    public void PublishOmsOrder(BEX.OMS.Domain.Order order) => _omsOrders.Add(order);
    public void PublishExecutionReport(BEX.OMS.Domain.ExecutionReport report) => _executionReports.Add(report);
}