namespace BEX.Risk.Domain;

/// <summary>
/// Inbound port for post-execution fill correlation. Per the event-driven design
/// (docs/fx-strategy-engine-design.md) Risk consumes execution events and publishes
/// risk.breach; this is the consuming side of that contract.
///
/// Like the settlement hold gate, the port is deliberately plain: it knows only the
/// Risk-owned <see cref="ExecutionCorrelationEvent"/> wire record, so an upstream
/// producer (the Analytics TCA pipeline, OMS fills) feeds it without either context
/// referencing the other.
/// </summary>
public interface IRiskExecutionCorrelationConsumer
{
    /// <summary>
    /// Correlates one executed fill against the client's active risk limits.
    /// A fill that breaches a limit raises a <see cref="RiskBreach"/>. Returns the
    /// breaches raised for this fill — empty when the fill correlated clean, which
    /// is the normal case and not an error.
    /// </summary>
    IReadOnlyList<RiskBreach> Consume(ExecutionCorrelationEvent executionEvent);
}
