using BEX.Risk.Domain;

namespace BEX.Risk.Infrastructure.Correlation;

/// <summary>
/// In-memory implementation of the post-execution correlation port: it takes one
/// executed fill (whatever upstream produced it — an OMS fill, or the Analytics TCA
/// pipeline) and tests it against the client's active risk limits, raising a
/// <see cref="RiskBreach"/> for every limit the fill breaches.
///
/// The consumer keeps the running exposure the limits are measured against:
/// <list type="bullet">
///   <item><description><see cref="RiskLimitType.MaxOrderSize"/> is a per-fill cap, so it is measured
///   against this fill's executed quantity.</description></item>
///   <item><description><see cref="RiskLimitType.PositionLimit"/> is measured against the cumulative
///   executed notional for that client and instrument.</description></item>
///   <item><description><see cref="RiskLimitType.CreditLimit"/> is measured against the client's
///   cumulative executed notional across all instruments <b>plus</b> the cumulative implementation
///   shortfall carried on the wire record — execution cost consumes the credit line, which is the
///   whole reason the TCA figures travel to Risk rather than just the fill size.</description></item>
/// </list>
///
/// Severity policy (a new policy introduced with this feature — no threshold policy exists in
/// docs/ today, so it is stated here rather than implied): a fill that exceeds a limit is a
/// <see cref="RiskSeverity.Warning"/>; a fill that reaches 1.25× the limit is
/// <see cref="RiskSeverity.Critical"/>.
///
/// Delivery is at-least-once, as Pub/Sub is: a trade already correlated is ignored, so a
/// redelivery does not double-count exposure or duplicate the breach.
/// </summary>
public sealed class InMemoryRiskExecutionCorrelationConsumer : IRiskExecutionCorrelationConsumer
{
    /// <summary>
    /// Overshoot multiplier above which a limit breach is escalated to Critical.
    /// </summary>
    public const decimal CriticalOvershootMultiplier = 1.25m;

    private readonly IRiskLimitRepository _riskLimitRepository;
    private readonly IRiskBreachRepository _riskBreachRepository;
    private readonly Dictionary<string, decimal> _executedNotional = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _correlatedTrades = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();

    public InMemoryRiskExecutionCorrelationConsumer(IRiskLimitRepository riskLimitRepository,
        IRiskBreachRepository riskBreachRepository)
    {
        _riskLimitRepository = riskLimitRepository;
        _riskBreachRepository = riskBreachRepository;
    }

    public IReadOnlyList<RiskBreach> Consume(ExecutionCorrelationEvent executionEvent)
    {
        ArgumentNullException.ThrowIfNull(executionEvent);

        var breaches = new List<RiskBreach>();

        var positionKey = PositionKey(executionEvent.ClientId, executionEvent.InstrumentId);
        var creditKey = CreditKey(executionEvent.ClientId);
        var creditNotional = executionEvent.ExecutedNotional + executionEvent.ImplementationShortfall;

        decimal positionTotal;
        decimal creditTotal;

        lock (_gate)
        {
            // At-least-once delivery: a redelivered fill is correlated exactly once.
            if (!_correlatedTrades.Add(executionEvent.TradeId))
            {
                return breaches;
            }

            _executedNotional[positionKey] = Get(_executedNotional, positionKey) + executionEvent.ExecutedNotional;
            _executedNotional[creditKey] = Get(_executedNotional, creditKey) + creditNotional;

            positionTotal = _executedNotional[positionKey];
            creditTotal = _executedNotional[creditKey];
        }

        // Materialize: the in-memory repository doubles hand back deferred LINQ queries.
        var activeLimits = _riskLimitRepository.GetActiveByClientId(executionEvent.ClientId, executionEvent.InstrumentId).ToList();
        Console.WriteLine($"[Consumer] Client {executionEvent.ClientId}, Instrument {executionEvent.InstrumentId} -> {activeLimits.Count} active limits");
        foreach (var limit in activeLimits)
        {
            Console.WriteLine($"[Consumer] Limit {limit.LimitId}: {limit.LimitType}={limit.LimitValue}, IsActive={limit.IsActive}");

            var actualValue = limit.LimitType switch
            {
                RiskLimitType.MaxOrderSize => executionEvent.ExecutedQuantity,
                RiskLimitType.PositionLimit => positionTotal,
                RiskLimitType.CreditLimit => creditTotal,
                _ => 0m,
            };

            Console.WriteLine($"[Consumer] Actual value: {actualValue}, Limit: {limit.LimitValue}, Ratio: {actualValue / limit.LimitValue}");

            if (actualValue <= limit.LimitValue)
            {
                Console.WriteLine($"[Consumer] No breach: actual ({actualValue}) <= limit ({limit.LimitValue})");
                continue;
            }

            var severity = actualValue >= limit.LimitValue * CriticalOvershootMultiplier
                ? RiskSeverity.Critical
                : RiskSeverity.Warning;

            var breach = new RiskBreach(
                Guid.NewGuid().ToString("N"),
                executionEvent.OrderId,
                executionEvent.ClientId,
                executionEvent.InstrumentId,
                CheckTypeFor(limit.LimitType),
                severity,
                ReasonFor(limit, actualValue, executionEvent),
                limit.LimitValue,
                actualValue,
                executionEvent.CorrelatedAtUtc);

            _riskBreachRepository.Add(breach);
            breaches.Add(breach);
            Console.WriteLine($"[Consumer] Breach added: {breach.CheckType} {breach.Severity}");
        }

        return breaches;
    }

    /// <summary>
    /// Executed notional accumulated for a client/instrument, including implementation
    /// shortfall on the client's credit line. Exposed so a reader (or a test) can see the
    /// exposure the next correlation will be measured against.
    /// </summary>
    public decimal GetCorrelatedNotional(string clientId, string instrumentId)
    {
        lock (_gate)
        {
            return Get(_executedNotional, PositionKey(clientId, instrumentId));
        }
    }

    /// <summary>
    /// Executed notional plus implementation shortfall accumulated on a client's credit line.
    /// </summary>
    public decimal GetCorrelatedCreditExposure(string clientId)
    {
        lock (_gate)
        {
            return Get(_executedNotional, CreditKey(clientId));
        }
    }

    private static RiskCheckType CheckTypeFor(RiskLimitType limitType) => limitType switch
    {
        RiskLimitType.MaxOrderSize => RiskCheckType.MaxOrderSize,
        RiskLimitType.PositionLimit => RiskCheckType.PositionLimit,
        RiskLimitType.CreditLimit => RiskCheckType.CreditLimit,
        _ => RiskCheckType.KillSwitch,
    };

    private static string ReasonFor(RiskLimit limit, decimal actualValue, ExecutionCorrelationEvent executionEvent) =>
        limit.LimitType switch
        {
            RiskLimitType.MaxOrderSize =>
                $"Executed quantity {executionEvent.ExecutedQuantity} for trade '{executionEvent.TradeId}' exceeds MaxOrderSize limit {limit.LimitValue} (limit '{limit.LimitId}').",
            RiskLimitType.PositionLimit =>
                $"Correlated position notional {actualValue} for '{executionEvent.InstrumentId}' exceeds PositionLimit {limit.LimitValue} (limit '{limit.LimitId}').",
            _ =>
                $"Correlated credit exposure {actualValue} (notional plus implementation shortfall " +
                $"{executionEvent.ImplementationShortfall}) exceeds CreditLimit {limit.LimitValue} (limit '{limit.LimitId}').",
        };

    private static string PositionKey(string clientId, string instrumentId) => $"{clientId}|{instrumentId}";

    private static string CreditKey(string clientId) => clientId;

    private static decimal Get(Dictionary<string, decimal> ledger, string key) =>
        ledger.TryGetValue(key, out var value) ? value : 0m;
}
