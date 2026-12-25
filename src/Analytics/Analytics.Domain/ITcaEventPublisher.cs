namespace BEX.Analytics.Domain;

/// <summary>
/// Port for publishing TCA events into the analytics event backbone. The
/// production implementation publishes to the bex-tca-events Pub/Sub topic;
/// it is GCP-free here so the TCA service and its tests run hermetically.
/// Once item #13's workload-identity pipeline lands, the in-memory double is
/// swapped for the Pub/Sub publisher — same port, no Analytics service change.
/// </summary>
public interface ITcaEventPublisher
{
    void Publish(TcaEvent tcaEvent);
}
