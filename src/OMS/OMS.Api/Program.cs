using System.Text.Json.Serialization;
using BEX.OMS.Api;
using BEX.OMS.Application;
using BEX.OMS.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Enums travel as strings ("Buy"/"Filled") on the wire, not numbers — System.Text.Json's
// default would bind/serialize them as 0/1, which is not the API surface partners or the
// internal workbench would program against.
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// OpenAPI document at /openapi/v1.json (from the Microsoft.AspNetCore.OpenApi package).
// A Swagger UI surface can be enabled later by adding the Microsoft.AspNetCore.SwaggerUI
// package and MapSwagger() once that's in scope; not wired here to keep the restore minimal.
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

// Application layer (delegates to Infrastructure for Cloud SQL repositories)
builder.Services.AddOmsApplication(builder.Configuration);

var app = builder.Build();

// Minimal error mapping for the MVP: predictable domain failures — order not found,
// invalid state transitions, etc. — surface as 400 with the domain's own message.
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
app.MapOmsEndpoints();

app.MapDefaultEndpoints();

app.Run();