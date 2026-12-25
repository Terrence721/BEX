namespace BEX.Compliance.Infrastructure.Publishers;

using BEX.Compliance.Domain;

/// <summary>
/// In-memory ISurveillanceAlertPublisher (stands in for the settlement-backed
/// publisher pipeline until the cross-context bridge lands). Captures the
/// published events so callers — and the integration tests — can assert on
/// what the Settlement service would have processed.
/// </summary>
public sealed class InMemoryComplianceAlertPublisher : ISurveillanceAlertPublisher
{
    private readonly List<ComplianceAlertEvent> _events = new();

    public void Publish(ComplianceAlertEvent alertEvent) => _events.Add(alertEvent);

    public IReadOnlyList<ComplianceAlertEvent> Published => _events.ToList();
}