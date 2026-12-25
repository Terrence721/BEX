using BEX.StrategyEngine.Domain;
using Microsoft.AspNetCore.SignalR;

namespace BEX.StrategyEngine.Api;

/// <summary>
/// SignalR hub that broadcasts market data updates to connected frontend clients.
/// Connected workbench pages receive every tick as it arrives, enabling incremental
/// blotter updates (only changed rows) rather than full re-renders.
/// The endpoint pushes ticks to this hub's clients via IHubContext<PriceHub>.
/// </summary>
public class PriceHub : Hub
{
    private static readonly List<string> ConnectedClientIds = new();
    private static readonly Dictionary<string, Tick> LatestTicks = new();

    public override Task OnConnectedAsync()
    {
        var connectionId = Context.ConnectionId;
        ConnectedClientIds.Add(connectionId);
        // Send initial state for all known ticks so a freshly-connected blotter isn't empty
        foreach (var tick in LatestTicks.Values)
        {
            Clients.Client(connectionId).SendAsync("receivePrice", tick.InstrumentId, tick.Bid, tick.Offer, tick.Timestamp.ToString());
        }
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        ConnectedClientIds.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Records a tick for new-connection catch-up. Called from the market-data endpoint.
    /// </summary>
    public static void CacheTick(Tick tick) => LatestTicks[tick.InstrumentId] = tick;
}