using BEX.OMS.Api;
using BEX.OMS.Application;
using BEX.OMS.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Enums travel as strings ("Buy"/"Filled") on the wire, not numbers — System.Text.Json's
// default would bind/serialize them as 0/1, which is not the API surface partners or the
// internal workbench would program against. The converter lives on the OMS enums themselves
// ([JsonConverter] on OrderSide/OrderStatus/...) rather than in global JsonOptions, so the
// string binding is scoped to just these enums instead of every type the host serializes.
//
// (Separate, already-fixed OpenAPI note: /openapi/v1.json used to 500 because the Order
// record's `DateTimeOffset CreatedAt = default` parameter default made STJ's
// JsonSchemaExporter throw — it serializes primary-constructor parameter defaults into the
// schema and cannot round-trip default(DateTimeOffset). CreatedAt is now a required
// positional argument, so the OpenAPI document exports cleanly.)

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