using System.Text.Json.Serialization;
using BEX.Analytics.Application;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddAnalyticsApplication(builder.Configuration);

// OpenAPI document at /openapi/v1.json (from the Microsoft.AspNetCore.OpenApi package).
builder.Services.AddOpenApi();
// Swagger UI
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Minimal error mapping (mirrors OMS.Api): predictable domain failures — a TCA record
// submitted without its required ids, etc. — surface as 400 with the domain's message.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (InvalidOperationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

app.MapAnalyticsEndpoints();

app.MapOpenApi();
app.MapSwagger();

app.MapDefaultEndpoints();

app.Run();