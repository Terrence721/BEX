namespace BEX.Compliance.Domain;

/// <summary>
/// Port for publishing compliance alert events to downstream consumers. The
/// production implementation publishes to a cross-context event backbone;
/// it is GCP-free here so the Compliance service and its tests run hermetically.
/// </summary>
public interface ISurveillanceAlertPublisher
{
    void Publish(ComplianceAlertEvent alertEvent);
}