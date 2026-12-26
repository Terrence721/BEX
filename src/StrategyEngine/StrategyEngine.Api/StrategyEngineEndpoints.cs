using BEX.StrategyEngine.Domain;
using Microsoft.AspNetCore.SignalR;

namespace BEX.StrategyEngine.Api;

public static class StrategyEngineEndpoints
{
    public static IEndpointRouteBuilder MapStrategyEngineEndpoints(this IEndpointRouteBuilder app)
    {
        // Market-data feed: pushes a tick into the shared price provider AND broadcasts it over
        // SignalR so the internal workbench blotter receives real-time updates incrementally.
        // Stands in for the Pricing service's `rate.updated` event until the real feed (Phase 1,
        // Cloud SQL/Pub-Sub) exists.
        app.MapPost("/api/strategy-engine/market-data", (TickDto dto, IMarketDataReactive marketData, IHubContext<PriceHub> hubContext) =>
        {
            var tick = new Tick(dto.InstrumentId, dto.Bid, dto.Offer, DateTimeOffset.UtcNow);
            marketData.OnMarketDataUpdate(tick);
            // Cache for new-connection catch-up and broadcast to connected workbench clients
            PriceHub.CacheTick(tick);
            _ = hubContext.Clients.All.SendAsync("receivePrice", tick.InstrumentId, tick.Bid, tick.Offer, tick.Timestamp.ToString());
            // Accepted with the tick that was applied, so the caller can confirm what the feed took
            // (an empty 202 gave the workbench nothing to show).
            return Results.Accepted($"api/strategy-engine/market-data/{tick.InstrumentId}", new TickAckDto(tick.InstrumentId, tick.Bid, tick.Offer, tick.Timestamp));
        })
        .WithName("PostMarketData");

        // Quote request: resolve the client's quoting strategy for (ClientId, InstrumentClass),
        // then ask it for a two-way quote.
        app.MapPost("/api/strategy-engine/quotes", (QuoteRequestDto dto, IQuotingStrategyFactory quotingStrategies) =>
        {
            var strategy = quotingStrategies.ResolveQuotingStrategy(dto.ClientId, dto.InstrumentClass);
            var quote = strategy.GetQuote(new RequestContext(dto.ClientId, dto.InstrumentId, dto.RequestedSize));
            return Results.Ok(quote);
        })
        .WithName("PostQuote");

        // Execution request: resolve the client's execution strategy, hand it the order, return the plan.
        app.MapPost("/api/strategy-engine/executions", (ExecutionRequestDto dto, IExecutionStrategyFactory executionStrategies) =>
        {
            var strategy = executionStrategies.ResolveExecutionStrategy(dto.ClientId, dto.InstrumentClass);
            var order = new Order(dto.Order.OrderId, dto.ClientId, dto.Order.InstrumentId, dto.Order.Side, dto.Order.Qty);
            var plan = strategy.Execute(order);
            return Results.Ok(plan);
        })
        .WithName("PostExecution");

        // Execution plan lookup: re-run the client's execution strategy for a known order id so the
        // workbench can render a plan without re-submitting. Resolves the client-1 Futures -> twap-1
        // assignment for the workbench's default instrument class; the seeded price provider returns a
        // live price instead of the "No market data received yet" 400.
        // cspell:ignore twap
        app.MapGet("/api/strategy-engine/executions/{orderId}", static (string orderId, IExecutionStrategyFactory executionStrategies) =>
        {
            var strategy = executionStrategies.ResolveExecutionStrategy("client-1", "Futures");
            // cspell:ignore GBPUSD
            var order = new Order(orderId, "client-1", "GBPUSD", OrderSide.Buy, 250m);
            var plan = strategy.Execute(order);
            return Results.Ok(plan);
        })
        .WithName("GetExecutionPlan");

        return app;
    }

    public sealed record TickDto(string InstrumentId, decimal Bid, decimal Offer);

    public sealed record TickAckDto(string InstrumentId, decimal Bid, decimal Offer, DateTimeOffset Timestamp);

    public sealed record QuoteRequestDto(string ClientId, string InstrumentClass, string InstrumentId, decimal RequestedSize);

    public sealed record OrderDto(string OrderId, string InstrumentId, OrderSide Side, decimal Qty);

    public sealed record ExecutionRequestDto(string ClientId, string InstrumentClass, OrderDto Order);
}
