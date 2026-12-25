using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using Microsoft.AspNetCore.Http;

public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        // Record a TCA entry for a filled trade
        app.MapPost("/api/analytics/tca", async (RecordTcaRequest dto, ITcaService tcaService, CancellationToken ct) =>
        {
            try
            {
                var record = await tcaService.RecordAsync(
                    dto.TradeId,
                    dto.OrderId,
                    dto.ClientId,
                    dto.InstrumentId,
                    dto.ArrivalPrice,
                    dto.ExecutionPrice,
                    dto.Quantity,
                    dto.Commission,
                    ct);
                return Results.Ok(record);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        })
        .WithName("RecordTca")
        .Produces<TcaRecord>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get TCA records for a client
        app.MapGet("/api/analytics/tca/client/{clientId}", async (string clientId, ITcaService tcaService, CancellationToken ct) =>
        {
            var records = await tcaService.GetByClientAsync(clientId, ct);
            return Results.Ok(records);
        })
        .WithName("GetTcaByClient")
        .Produces<IEnumerable<TcaRecord>>(StatusCodes.Status200OK);

        // Get TCA summary for a client
        app.MapGet("/api/analytics/tca/client/{clientId}/summary", async (string clientId, ITcaService tcaService, CancellationToken ct) =>
        {
            var summary = await tcaService.SummarizeByClientAsync(clientId, ct);
            return Results.Ok(summary);
        })
        .WithName("GetTcaSummaryByClient")
        .Produces<TcaSummary>(StatusCodes.Status200OK);

        // Get TCA summary for an instrument
        app.MapGet("/api/analytics/tca/instrument/{instrumentId}/summary", async (string instrumentId, ITcaService tcaService, CancellationToken ct) =>
        {
            var summary = await tcaService.SummarizeByInstrumentAsync(instrumentId, ct);
            return Results.Ok(summary);
        })
        .WithName("GetTcaSummaryByInstrument")
        .Produces<TcaSummary>(StatusCodes.Status200OK);

        return app;
    }

    public sealed record RecordTcaRequest(
        string TradeId,
        string OrderId,
        string ClientId,
        string InstrumentId,
        decimal ArrivalPrice,
        decimal ExecutionPrice,
        decimal Quantity,
        decimal Commission);
}