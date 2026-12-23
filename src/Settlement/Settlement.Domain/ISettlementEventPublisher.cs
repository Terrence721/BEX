namespace BEX.Settlement.Domain;

/// <summary>
/// Port for publishing settlement events into the trade-events backbone. The
/// production implementation publishes to the <c>trade.settled</c> Pub/Sub topic;
/// it is GCP-free here so the Settlement service and its tests run hermetically.
/// </summary>
public interface ISettlementEventPublisher
{
    void Publish(SettlementEvent settlementEvent);
}
