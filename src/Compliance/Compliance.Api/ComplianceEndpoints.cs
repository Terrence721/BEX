namespace BEX.Compliance.Api;

using BEX.Compliance.Application;
using BEX.Compliance.Domain;
using Microsoft.AspNetCore.Mvc;

public static class ComplianceEndpoints
{
    public static IEndpointRouteBuilder MapComplianceEndpoints(this IEndpointRouteBuilder app)
    {
        // Record a new surveillance alert
        app.MapPost("/api/compliance/alerts", async (RecordAlertRequest dto, ISurveillanceService surveillanceService) =>
        {
            var alert = await surveillanceService.RecordAlertAsync(
                dto.OrderId,
                dto.ClientId,
                dto.InstrumentId,
                dto.RuleId,
                dto.CheckType,
                dto.Severity,
                dto.Reason,
                dto.LimitValue,
                dto.ActualValue);
            return Results.Ok(alert);
        })
        .WithName("RecordAlert")
        .Produces<SurveillanceAlert>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get all surveillance alerts for a client
        app.MapGet("/api/compliance/alerts/client/{clientId}", async (string clientId, ISurveillanceService surveillanceService) =>
        {
            var alerts = await surveillanceService.GetAlertsByClientAsync(clientId);
            return Results.Ok(alerts);
        })
        .WithName("GetAlertsByClient")
        .Produces<IEnumerable<SurveillanceAlert>>(StatusCodes.Status200OK);

        // Get all surveillance alerts by severity
        app.MapGet("/api/compliance/alerts/severity/{severity}", async (SurveillanceSeverity severity, ISurveillanceService surveillanceService) =>
        {
            var alerts = await surveillanceService.GetAlertsBySeverityAsync(severity);
            return Results.Ok(alerts);
        })
        .WithName("GetAlertsBySeverity")
        .Produces<IEnumerable<SurveillanceAlert>>(StatusCodes.Status200OK);

        // Get all surveillance alerts by check type
        app.MapGet("/api/compliance/alerts/checktype/{checkType}", async (string checkType, ISurveillanceService surveillanceService) =>
        {
            var alerts = await surveillanceService.GetAlertsByCheckTypeAsync(checkType);
            return Results.Ok(alerts);
        })
        .WithName("GetAlertsByCheckType")
        .Produces<IEnumerable<SurveillanceAlert>>(StatusCodes.Status200OK);

        // Get all unacknowledged surveillance alerts
        app.MapGet("/api/compliance/alerts/unacknowledged", async (ISurveillanceService surveillanceService) =>
        {
            var alerts = await surveillanceService.GetUnacknowledgedAlertsAsync();
            return Results.Ok(alerts);
        })
        .WithName("GetUnacknowledgedAlerts")
        .Produces<IEnumerable<SurveillanceAlert>>(StatusCodes.Status200OK);

        // Acknowledge a surveillance alert
        app.MapPost("/api/compliance/alerts/{alertId}/acknowledge", async (string alertId, ISurveillanceService surveillanceService) =>
        {
            var acknowledged = await surveillanceService.AcknowledgeAlertAsync(alertId);
            return acknowledged ? Results.NoContent() : Results.NotFound();
        })
        .WithName("AcknowledgeAlert")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record RecordAlertRequest(
        string OrderId,
        string ClientId,
        string InstrumentId,
        string RuleId,
        string CheckType,
        SurveillanceSeverity Severity,
        string Reason,
        decimal LimitValue,
        decimal ActualValue);
}
