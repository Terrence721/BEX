using System.Text.Json.Serialization;
using BEX.ReferenceData.Api;
using BEX.ReferenceData.Application;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Enums travel as strings ("FxSpot"/"MoneyMarket") on the wire, not numbers.
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// OpenAPI document at /openapi/v1.json (from the Microsoft.AspNetCore.OpenApi package).
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

// Application layer (delegates to Infrastructure for the reference data store)
builder.Services.AddReferenceDataApplication(builder.Configuration);

var app = builder.Build();

// Minimal error mapping for the MVP: predictable domain failures surface as 400
// with the domain's own message.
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

app.MapOpenApi();
app.MapSwagger();
app.MapReferenceDataEndpoints();

app.MapDefaultEndpoints();

app.Run();
