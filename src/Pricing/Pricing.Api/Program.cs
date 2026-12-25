using System.Text.Json.Serialization;
using BEX.Pricing.Application;
using BEX.Pricing.Domain;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Enums travel as strings (for example, the pricing-model values) on the wire, not numbers —
// System.Text.Json's default would bind/serialize them as 0/1, which is not the API surface
// partners or the internal workbench would program against.
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Application layer (delegates to Infrastructure for Cloud SQL repositories)
builder.Services.AddPricingApplication(builder.Configuration);

// OpenAPI document at /openapi/v1.json (from the Microsoft.AspNetCore.OpenApi package).
builder.Services.AddOpenApi();
// Swagger UI
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Minimal error mapping for the MVP: predictable domain failures — invalid pricing
// parameters, etc. — surface as 400 with the domain's own message.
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

app.MapPricingEndpoints();

app.MapOpenApi();
app.MapSwagger();

app.MapDefaultEndpoints();

app.Run();
