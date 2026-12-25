namespace BEX.Settlement.Api;

using BEX.Settlement.Application;
using BEX.Settlement.Domain;

public static class SettlementEndpoints
{
    public static IEndpointRouteBuilder MapSettlementEndpoints(this IEndpointRouteBuilder app)
    {
        // Create a settlement instruction for a filled trade
        app.MapPost("/api/settlement/instructions", async (CreateInstructionRequest dto, ISettlementService settlementService) =>
        {
            var instruction = await settlementService.CreateInstructionAsync(
                dto.TradeId,
                dto.OrderId,
                dto.ClientId,
                dto.InstrumentId,
                dto.Side,
                dto.ExecPrice,
                dto.ExecQty,
                dto.Counterparty,
                dto.SsiReference,
                dto.Method,
                dto.SettlementDateUtc);
            return Results.Ok(instruction);
        })
        .WithName("CreateSettlementInstruction")
        .Produces<SettlementInstruction>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get a settlement instruction by ID
        app.MapGet("/api/settlement/instructions/{settlementId}", async (string settlementId, ISettlementService settlementService) =>
        {
            var instruction = await settlementService.GetByIdAsync(settlementId);
            return instruction is null ? Results.NotFound() : Results.Ok(instruction);
        })
        .WithName("GetSettlementInstruction")
        .Produces<SettlementInstruction>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Get all settlement instructions for a client
        app.MapGet("/api/settlement/instructions/client/{clientId}", async (string clientId, ISettlementService settlementService) =>
        {
            var instructions = await settlementService.GetByClientAsync(clientId);
            return Results.Ok(instructions);
        })
        .WithName("GetSettlementInstructionsByClient")
        .Produces<IEnumerable<SettlementInstruction>>(StatusCodes.Status200OK);

        // Get all settlement instructions for a trade
        app.MapGet("/api/settlement/instructions/trade/{tradeId}", async (string tradeId, ISettlementService settlementService) =>
        {
            var instructions = await settlementService.GetByTradeAsync(tradeId);
            return Results.Ok(instructions);
        })
        .WithName("GetSettlementInstructionsByTrade")
        .Produces<IEnumerable<SettlementInstruction>>(StatusCodes.Status200OK);

        // Get all settlement instructions by status
        app.MapGet("/api/settlement/instructions/status/{status}", async (SettlementStatus status, ISettlementService settlementService) =>
        {
            var instructions = await settlementService.GetByStatusAsync(status);
            return Results.Ok(instructions);
        })
        .WithName("GetSettlementInstructionsByStatus")
        .Produces<IEnumerable<SettlementInstruction>>(StatusCodes.Status200OK);

        // Get all pending settlement instructions
        app.MapGet("/api/settlement/instructions/pending", async (ISettlementService settlementService) =>
        {
            var instructions = await settlementService.GetPendingAsync();
            return Results.Ok(instructions);
        })
        .WithName("GetPendingSettlementInstructions")
        .Produces<IEnumerable<SettlementInstruction>>(StatusCodes.Status200OK);

        // Confirm a settlement instruction
        app.MapPost("/api/settlement/instructions/{settlementId}/confirm", async (string settlementId, ISettlementService settlementService) =>
        {
            var confirmed = await settlementService.ConfirmAsync(settlementId);
            return confirmed ? Results.NoContent() : Results.NotFound();
        })
        .WithName("ConfirmSettlementInstruction")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // Mark a settlement instruction as settled
        app.MapPost("/api/settlement/instructions/{settlementId}/settle", async (string settlementId, ISettlementService settlementService) =>
        {
            var settled = await settlementService.SettleAsync(settlementId);
            return settled ? Results.NoContent() : Results.NotFound();
        })
        .WithName("SettleInstruction")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        // Fail a settlement instruction
        app.MapPost("/api/settlement/instructions/{settlementId}/fail", async (string settlementId, FailInstructionRequest dto, ISettlementService settlementService) =>
        {
            var failed = await settlementService.FailAsync(settlementId, dto.Reason);
            return failed ? Results.NoContent() : Results.NotFound();
        })
        .WithName("FailSettlementInstruction")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record CreateInstructionRequest(
        string TradeId,
        string OrderId,
        string ClientId,
        string InstrumentId,
        string Side,
        decimal ExecPrice,
        decimal ExecQty,
        string Counterparty,
        string SsiReference,
        SettlementMethod Method,
        DateTimeOffset? SettlementDateUtc = null);

    public sealed record FailInstructionRequest(string Reason);
}
