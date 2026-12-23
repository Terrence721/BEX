using BEX.OMS.Application;
using BEX.OMS.Domain;

namespace BEX.OMS.Api;

public static class OmsEndpoints
{
    public static IEndpointRouteBuilder MapOmsEndpoints(this IEndpointRouteBuilder app)
    {
        // Submit a new order
        app.MapPost("/api/oms/orders", async (SubmitOrderDto dto, IOrderService orderService) =>
        {
            var order = new Order(
                dto.OrderId,
                dto.ClientId,
                dto.InstrumentId,
                dto.Side,
                dto.Qty,
                dto.Type,
                dto.LimitPrice,
                dto.TimeInForce,
                OrderStatus.New,
                DateTimeOffset.UtcNow);

            var report = await orderService.SubmitOrderAsync(order);
            return Results.Ok(report);
        })
        .WithName("SubmitOrder")
        .Produces<ExecutionReport>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Cancel an order
        app.MapPost("/api/oms/orders/{orderId}/cancel", async (string orderId, IOrderService orderService) =>
        {
            var report = await orderService.CancelOrderAsync(orderId);
            return Results.Ok(report);
        })
        .WithName("CancelOrder")
        .Produces<ExecutionReport>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Replace (modify) an order
        app.MapPost("/api/oms/orders/{orderId}/replace", async (string orderId, ReplaceOrderDto dto, IOrderService orderService) =>
        {
            var report = await orderService.ReplaceOrderAsync(orderId, dto.NewQty, dto.NewLimitPrice);
            return Results.Ok(report);
        })
        .WithName("ReplaceOrder")
        .Produces<ExecutionReport>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest);

        // Get an order by ID
        app.MapGet("/api/oms/orders/{orderId}", async (string orderId, IOrderService orderService) =>
        {
            var order = await orderService.GetOrderAsync(orderId);
            return order is not null ? Results.Ok(order) : Results.NotFound();
        })
        .WithName("GetOrder")
        .Produces<Order>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Get all orders for a client
        app.MapGet("/api/oms/clients/{clientId}/orders", async (string clientId, IOrderService orderService) =>
        {
            var orders = await orderService.GetOrdersByClientAsync(clientId);
            return Results.Ok(orders);
        })
        .WithName("GetOrdersByClient")
        .Produces<IEnumerable<Order>>(StatusCodes.Status200OK);

        // Get open orders for a client
        app.MapGet("/api/oms/clients/{clientId}/orders/open", async (string clientId, IOrderService orderService) =>
        {
            var orders = await orderService.GetOpenOrdersByClientAsync(clientId);
            return Results.Ok(orders);
        })
        .WithName("GetOpenOrdersByClient")
        .Produces<IEnumerable<Order>>(StatusCodes.Status200OK);

        // Onboard a new client
        app.MapPost("/api/oms/clients", async (OnboardClientDto dto, IClientService clientService) =>
        {
            var client = await clientService.OnboardClientAsync(dto.ClientId, dto.Name, dto.Type,
                dto.CountryCode, dto.TaxId);
            return Results.Created($"/api/oms/clients/{client.ClientId}", client);
        })
        .WithName("OnboardClient")
        .Produces<Client>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);

        // Get a client by ID
        app.MapGet("/api/oms/clients/{clientId}", async (string clientId, IClientService clientService) =>
        {
            var client = await clientService.GetClientAsync(clientId);
            return client is not null ? Results.Ok(client) : Results.NotFound();
        })
        .WithName("GetClient")
        .Produces<Client>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Update an existing client
        app.MapPut("/api/oms/clients/{clientId}", async (string clientId, UpdateClientDto dto, IClientService clientService) =>
        {
            try
            {
                var client = await clientService.UpdateClientAsync(clientId, dto.Name, dto.Type,
                    dto.CountryCode, dto.TaxId, dto.IsActive);
                return Results.Ok(client);
            }
            catch (InvalidOperationException)
            {
                return Results.NotFound();
            }
        })
        .WithName("UpdateClient")
        .Produces<Client>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // Get all clients of a given type
        app.MapGet("/api/oms/clients", static async ([Microsoft.AspNetCore.Mvc.FromQuery] ClientType type, IClientService clientService) =>
        {
            var clients = await clientService.GetClientsByTypeAsync(type);
            return Results.Ok(clients);
        })
        .WithName("GetClientsByType")
        .Produces<IEnumerable<Client>>(StatusCodes.Status200OK);

        // Get execution reports for an order
        app.MapGet("/api/oms/orders/{orderId}/executions", async (string orderId, IExecutionReportService executionReportService) =>
        {
            var reports = await executionReportService.GetExecutionReportsAsync(orderId);
            return Results.Ok(reports);
        })
        .WithName("GetExecutionReports")
        .Produces<IEnumerable<ExecutionReport>>(StatusCodes.Status200OK);

        // Get latest execution report for an order
        app.MapGet("/api/oms/orders/{orderId}/executions/latest", async (string orderId, IExecutionReportService executionReportService) =>
        {
            var report = await executionReportService.GetLatestExecutionReportAsync(orderId);
            return report is not null ? Results.Ok(report) : Results.NotFound();
        })
        .WithName("GetLatestExecutionReport")
        .Produces<ExecutionReport>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    public sealed record SubmitOrderDto(
        string OrderId,
        string ClientId,
        string InstrumentId,
        OrderSide Side,
        decimal Qty,
        OrderType Type = OrderType.Market,
        decimal? LimitPrice = null,
        TimeInForce TimeInForce = TimeInForce.Day);

    public sealed record ReplaceOrderDto(
        decimal NewQty,
        decimal? NewLimitPrice = null);

    public sealed record OnboardClientDto(
        string ClientId,
        string Name,
        ClientType Type,
        string? CountryCode = null,
        string? TaxId = null);

    public sealed record UpdateClientDto(
        string? Name = null,
        ClientType? Type = null,
        string? CountryCode = null,
        string? TaxId = null,
        bool? IsActive = null);
}