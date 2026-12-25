using BEX.Risk.Application;
using BEX.Risk.Domain;

public static class RiskEndpoints
{
    public static IEndpointRouteBuilder MapRiskEndpoints(this IEndpointRouteBuilder app)
    {
        // Run pre-trade risk checks against an order
        app.MapPost("/api/risk/check", async (CheckRiskRequest dto, IRiskService riskService) =>
        {
            var checks = await riskService.CheckRiskAsync(dto.OrderId, dto.ClientId, dto.InstrumentId, dto.CheckType);
            return Results.Ok(checks);
        })
        .WithName("CheckRisk")
        .Produces<IEnumerable<RiskCheck>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get all risk checks for an order
        app.MapGet("/api/risk/checks/order/{orderId}", async (string orderId, IRiskService riskService) =>
        {
            var checks = await riskService.GetRiskChecksByOrderAsync(orderId);
            return Results.Ok(checks);
        })
        .WithName("GetRiskChecksByOrder")
        .Produces<IEnumerable<RiskCheck>>(StatusCodes.Status200OK);

        // Get all risk checks for a client
        app.MapGet("/api/risk/checks/client/{clientId}", async (string clientId, IRiskService riskService) =>
        {
            var checks = await riskService.GetRiskChecksByClientAsync(clientId);
            return Results.Ok(checks);
        })
        .WithName("GetRiskChecksByClient")
        .Produces<IEnumerable<RiskCheck>>(StatusCodes.Status200OK);

        // Get risk checks by status
        app.MapGet("/api/risk/checks/status/{status}", async (RiskStatus status, IRiskService riskService) =>
        {
            var checks = await riskService.GetRiskChecksByStatusAsync(status);
            return Results.Ok(checks);
        })
        .WithName("GetRiskChecksByStatus")
        .Produces<IEnumerable<RiskCheck>>(StatusCodes.Status200OK);

        // Get active risk limits for a client
        app.MapGet("/api/risk/limits/client/{clientId}", async (string clientId, string? instrumentId, IRiskService riskService) =>
        {
            var limits = await riskService.GetActiveRiskLimitsAsync(clientId, instrumentId);
            return Results.Ok(limits);
        })
        .WithName("GetActiveRiskLimits")
        .Produces<IEnumerable<RiskLimit>>(StatusCodes.Status200OK);

        // Set (create or update) a risk limit
        app.MapPost("/api/risk/limits", async (SetRiskLimitRequest dto, IRiskService riskService) =>
        {
            var limit = new RiskLimit(
                dto.LimitId,
                dto.ClientId,
                dto.InstrumentId,
                dto.LimitType,
                dto.LimitValue,
                dto.IsActive,
                DateTimeOffset.UtcNow);
            var result = await riskService.SetRiskLimitAsync(limit);
            return Results.Ok(result);
        })
        .WithName("SetRiskLimit")
        .Produces<RiskLimit>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Remove a risk limit
        app.MapDelete("/api/risk/limits/{limitId}", async (string limitId, IRiskService riskService) =>
        {
            var removed = await riskService.RemoveRiskLimitAsync(limitId);
            return removed ? Results.NoContent() : Results.NotFound();
        })
        .WithName("RemoveRiskLimit")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // Calculate Basel III required capital for a client's exposure
        app.MapPost("/api/risk/capital", async (CalculateCapitalRequest dto, IRiskService riskService) =>
        {
            var capital = await riskService.CalculateCapitalAsync(dto.ClientId, dto.ExposureAtDefault, dto.RiskWeight);
            return Results.Ok(capital);
        })
        .WithName("CalculateCapital")
        .Produces<BaselIIICapital>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get all unacknowledged risk breaches
        app.MapGet("/api/risk/breaches/unacknowledged", async (IRiskService riskService) =>
        {
            var breaches = await riskService.GetUnacknowledgedRiskBreachesAsync();
            return Results.Ok(breaches);
        })
        .WithName("GetUnacknowledgedRiskBreaches")
        .Produces<IEnumerable<RiskBreach>>(StatusCodes.Status200OK);

        // Get risk breaches for a client
        app.MapGet("/api/risk/breaches/client/{clientId}", async (string clientId, IRiskService riskService) =>
        {
            var breaches = await riskService.GetRiskBreachesByClientAsync(clientId);
            return Results.Ok(breaches);
        })
        .WithName("GetRiskBreachesByClient")
        .Produces<IEnumerable<RiskBreach>>(StatusCodes.Status200OK);

        // Get risk breaches by severity
        app.MapGet("/api/risk/breaches/severity/{severity}", async (RiskSeverity severity, IRiskService riskService) =>
        {
            var breaches = await riskService.GetRiskBreachesBySeverityAsync(severity);
            return Results.Ok(breaches);
        })
        .WithName("GetRiskBreachesBySeverity")
        .Produces<IEnumerable<RiskBreach>>(StatusCodes.Status200OK);

        // Acknowledge a risk breach
        app.MapPost("/api/risk/breaches/{breachId}/acknowledge", async (string breachId, IRiskService riskService) =>
        {
            var acknowledged = await riskService.AcknowledgeRiskBreachAsync(breachId);
            return acknowledged ? Results.NoContent() : Results.NotFound();
        })
        .WithName("AcknowledgeRiskBreach")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record CheckRiskRequest(
        string OrderId,
        string ClientId,
        string InstrumentId,
        RiskCheckType? CheckType = null);

    public sealed record SetRiskLimitRequest(
        string LimitId,
        string ClientId,
        string? InstrumentId,
        RiskLimitType LimitType,
        decimal LimitValue,
        bool IsActive = true);

    public sealed record CalculateCapitalRequest(
        string ClientId,
        decimal ExposureAtDefault,
        decimal RiskWeight);
}
