using BEX.Compliance.Domain;
using BEX.Settlement.Domain;

namespace BEX.Integration.Tests.InMemory;

/// <summary>
/// Test-side bridge for the cross-context obligation: an
/// <c>ISurveillanceAlertPublisher</c> that feeds Compliance's Critical-alert
/// wire events into a shared <c>ISettlementHoldGate</c>.
///
/// The production bounded contexts stay strictly isolated — Compliance exposes
/// a publisher port and a wire record; Settlement exposes an abstract hold-gate
/// port. Nothing in either project references the other. This bridge is where
/// the two meet, in test code only, mirroring how a real event backbone would
/// deliver a Compliance alert to the Settlement hold gate.
///
/// Only Critical alerts raise a hold (matching the Compliance service, which
/// already publishes only Critical). An acknowledged event releases the hold;
/// an unacknowledged one raises it.
/// </summary>
public sealed class ComplianceAlertSettlementBridge : ISurveillanceAlertPublisher
{
    private readonly ISettlementHoldGate _holdGate;

    public ComplianceAlertSettlementBridge(ISettlementHoldGate holdGate)
    {
        _holdGate = holdGate;
    }

    public void Publish(ComplianceAlertEvent alertEvent)
    {
        if (!string.Equals(alertEvent.Severity, "Critical", StringComparison.OrdinalIgnoreCase))
            return;

        if (alertEvent.Acknowledged)
            _holdGate.MarkReleased(alertEvent.ClientId);
        else
            _holdGate.MarkHeld(alertEvent.ClientId);
    }
}
