using BEX.StrategyEngine.Domain;

namespace BEX.StrategyEngine.Api;

public static class StrategyEngineEndpoints
{
    public static IEndpointRouteBuilder MapStrategyEngineEndpoints(this IEndpointRouteBuilder app)
    {
        // Market-data feed: pushes a tick into the shared price provider. Stands in for the Pricing
        // service's `rate.updated` event until the real feed (Phase 1, Cloud SQL/Pub-Sub) exists.
        app.MapPost("/api/market-data", (TickDto dto, IMarketDataReactive marketData) =>
        {
            marketData.OnMarketDataUpdate(new Tick(dto.InstrumentId, dto.Bid, dto.Offer, DateTimeOffset.UtcNow));
            return Results.Accepted();
        })
        .WithName("PostMarketData");

        // Quote request: resolve the client's quoting strategy for (ClientId, InstrumentClass),
        // then ask it for a two-way quote.
        app.MapPost("/api/quotes", (QuoteRequestDto dto, IQuotingStrategyFactory quotingStrategies) =>
        {
            var strategy = quotingStrategies.ResolveQuotingStrategy(dto.ClientId, dto.InstrumentClass);
            var quote = strategy.GetQuote(new RequestContext(dto.ClientId, dto.InstrumentId, dto.RequestedSize));
            return Results.Ok(quote);
        })
        .WithName("PostQuote");

        // Execution request: resolve the client's execution strategy, hand it the order, return the plan.
        app.MapPost("/api/executions", (ExecutionRequestDto dto, IExecutionStrategyFactory executionStrategies) =>
        {
            var strategy = executionStrategies.ResolveExecutionStrategy(dto.ClientId, dto.InstrumentClass);
            var order = new Order(dto.Order.OrderId, dto.ClientId, dto.Order.InstrumentId, dto.Order.Side, dto.Order.Qty);
            var plan = strategy.Execute(order);
            return Results.Ok(plan);
        })
        .WithName("PostExecution");

        return app;
    }

    public sealed record TickDto(string InstrumentId, decimal Bid, decimal Offer);

    public sealed record QuoteRequestDto(string ClientId, string InstrumentClass, string InstrumentId, decimal RequestedSize);

    public sealed record OrderDto(string OrderId, string InstrumentId, OrderSide Side, decimal Qty);

    public sealed record ExecutionRequestDto(string ClientId, string InstrumentClass, OrderDto Order);
}
