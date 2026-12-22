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
}