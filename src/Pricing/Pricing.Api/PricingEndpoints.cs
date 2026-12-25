using BEX.Pricing.Application;
using BEX.Pricing.Domain;

public static class PricingEndpoints
{
    public static IEndpointRouteBuilder MapPricingEndpoints(this IEndpointRouteBuilder app)
    {
        // Compute a price quote for an instrument
        app.MapPost("/api/pricing/quote", async (ComputeQuoteRequest dto, IPricingService pricingService) =>
        {
            var parameters = new PricingParameters(
                dto.InstrumentId,
                dto.SpotPrice,
                dto.StrikePrice,
                dto.Volatility,
                dto.RiskFreeRate,
                dto.TimeToExpiry,
                dto.Model);
            var quote = await pricingService.ComputePriceAsync(parameters);
            return Results.Ok(quote);
        })
        .WithName("ComputeQuote")
        .Produces<PricingQuote>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get a pricing quote by id
        app.MapGet("/api/pricing/quote/{quoteId}", async (string quoteId, IPricingService pricingService) =>
        {
            var quote = await pricingService.GetQuoteAsync(quoteId);
            return quote is null ? Results.NotFound() : Results.Ok(quote);
        })
        .WithName("GetQuote")
        .Produces<PricingQuote>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Get all pricing quotes for an instrument
        app.MapGet("/api/pricing/quotes/instrument/{instrumentId}", async (string instrumentId, IPricingService pricingService) =>
        {
            var quotes = await pricingService.GetQuotesByInstrumentAsync(instrumentId);
            return Results.Ok(quotes);
        })
        .WithName("GetQuotesByInstrument")
        .Produces<IEnumerable<PricingQuote>>(StatusCodes.Status200OK);

        // Get the latest pricing quote for an instrument
        app.MapGet("/api/pricing/quotes/instrument/{instrumentId}/latest", async (string instrumentId, IPricingService pricingService) =>
        {
            var quote = await pricingService.GetLatestQuoteAsync(instrumentId);
            return quote is null ? Results.NotFound() : Results.Ok(quote);
        })
        .WithName("GetLatestQuote")
        .Produces<PricingQuote>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Get all pricing quotes produced by a model
        app.MapGet("/api/pricing/quotes/model/{model}", async (PricingModel model, IPricingService pricingService) =>
        {
            var quotes = await pricingService.GetQuotesByModelAsync(model);
            return Results.Ok(quotes);
        })
        .WithName("GetQuotesByModel")
        .Produces<IEnumerable<PricingQuote>>(StatusCodes.Status200OK);

        // Remove a pricing quote
        app.MapDelete("/api/pricing/quote/{quoteId}", async (string quoteId, IPricingService pricingService) =>
        {
            var removed = await pricingService.RemoveQuoteAsync(quoteId);
            return removed ? Results.NoContent() : Results.NotFound();
        })
        .WithName("RemoveQuote")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record ComputeQuoteRequest(
        string InstrumentId,
        decimal SpotPrice,
        decimal StrikePrice,
        decimal Volatility,
        decimal RiskFreeRate,
        decimal TimeToExpiry,
        PricingModel Model = PricingModel.Market);
}
