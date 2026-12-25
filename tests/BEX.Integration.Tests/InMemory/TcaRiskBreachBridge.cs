using BEX.Analytics.Domain;
using BEX.Risk.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// Test-side bridge for the cross-context obligation: an
/// <c>ITcaEventPublisher</c> that feeds Analytics' TCA events into Risk's
/// <see cref="IRiskExecutionCorrelationConsumer"/>, raising <see cref="RiskBreach"/>
/// records when a fill breaches a client's active risk limits.
///
/// The production bounded contexts stay strictly isolated — Analytics exposes
/// a publisher port and a wire record (TcaEvent); Risk exposes an abstract
/// correlation port (IRiskExecutionCorrelationConsumer). This bridge is where
/// the two meet, in test code only, mirroring how a real event backbone would
/// deliver a TCA fill event to the Risk correlation consumer.
///
/// Only fills that breach a limit raise a breach (matching the Compliance→Settlement
/// model where only Critical alerts raise a hold). An at-least-once delivery
/// guarantee is enforced via a HashSet of correlated trade IDs shared with the
/// consumer.
/// </summary>
public sealed class TcaRiskBreachBridge : ITcaEventPublisher
{
    private readonly IRiskExecutionCorrelationConsumer _correlationConsumer;
    private readonly HashSet<string> _correlatedTradeIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TcaEvent> _published = new();

    public TcaRiskBreachBridge(IRiskExecutionCorrelationConsumer correlationConsumer)
        : this(correlationConsumer, new InMemoryRiskLimitRepository(), new InMemoryRiskBreachRepository())
    {
    }

    /// <summary>
    /// Constructs the bridge with shared repositories, so the Risk host observes
    /// the same limits and breaches as the Analytics host. The correlation consumer
    /// is built over those shared stores.
    /// </summary>
    public TcaRiskBreachBridge(InMemoryRiskLimitRepository limits, InMemoryRiskBreachRepository breaches)
        : this(new BEX.Risk.Infrastructure.Correlation.InMemoryRiskExecutionCorrelationConsumer(limits, breaches), limits, breaches)
    {
    }

    private TcaRiskBreachBridge(IRiskExecutionCorrelationConsumer correlationConsumer,
        InMemoryRiskLimitRepository limits, InMemoryRiskBreachRepository breaches)
    {
        _correlationConsumer = correlationConsumer;
        Limits = limits;
        Breaches = breaches;
    }

    /// <summary>
    /// Exposes the shared <see cref="IRiskExecutionCorrelationConsumer"/> so that
    /// the Risk host can use the same correlation instance as the Analytics host
    /// in cross-context obligation tests.
    /// </summary>
    public IRiskExecutionCorrelationConsumer CorrelationConsumer => _correlationConsumer;

    /// <summary>
    /// The shared breach store backing <see cref="CorrelationConsumer"/>, so the
    /// Risk host observes the same breaches the Analytics host raises.
    /// </summary>
    public InMemoryRiskBreachRepository Breaches { get; }

    /// <summary>
    /// The shared limit store backing <see cref="CorrelationConsumer"/>, so the
    /// Analytics host and Risk host evaluate against the same active limits.
    /// </summary>
    public InMemoryRiskLimitRepository Limits { get; }

    /// <summary>
    /// Events published by the bridge — exposed for test assertions.
    /// </summary>
    public IReadOnlyList<TcaEvent> Published => _published;

    public void Publish(TcaEvent tcaEvent)
    {
        // Capture the event for test assertions
        _published.Add(tcaEvent);

        // Map TcaEvent → ExecutionCorrelationEvent.
        // ExecutedQuantity maps directly from TcaEvent.Quantity.
        // ExecutedNotional = ExecutionPrice × Quantity (the notional of the filled trade).
        // SlippageBps and ImplementationShortfallBps are pre-computed in TcaEvent.
        // ImplementationShortfall carries the raw value from TcaEvent.
        var correlationEvent = new ExecutionCorrelationEvent(
            OrderId: tcaEvent.OrderId,
            TradeId: tcaEvent.TradeId,
            ClientId: tcaEvent.ClientId,
            InstrumentId: tcaEvent.InstrumentId,
            ExecutedQuantity: tcaEvent.Quantity,
            ExecutedNotional: tcaEvent.ExecutionPrice * tcaEvent.Quantity,
            SlippageBps: tcaEvent.SlippageBps,
            ImplementationShortfall: tcaEvent.ImplementationShortfall,
            ImplementationShortfallBps: tcaEvent.ImplementationShortfallBps,
            CorrelatedAtUtc: tcaEvent.AtUtc);

        // At-least-once delivery: ignore redeliveries of the same trade.
        if (!_correlatedTradeIds.Add(correlationEvent.TradeId))
            return;

        // Delegate to the risk correlation consumer; it will raise breaches
        // for any active limits the fill breaches, or return empty if clean.
        _correlationConsumer.Consume(correlationEvent);
    }
}