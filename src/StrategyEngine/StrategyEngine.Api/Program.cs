using System.Text.Json.Serialization;
using BEX.StrategyEngine.Api;
using BEX.StrategyEngine.Domain;

var builder = WebApplication.CreateBuilder(args);

// Enums travel as strings ("Buy"/"Filled") on the wire, not numbers — System.Text.Json's
// default would bind/serialize them as 0/1, which is not the API surface partners or the
// internal workbench would program against.
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// OpenAPI document at /openapi/v1.json (from the Microsoft.AspNetCore.OpenApi package).
// A Swagger UI surface can be enabled later by adding the Microsoft.AspNetCore.SwaggerUI
// package and MapSwagger() once that's in scope; not wired here to keep the restore minimal.
builder.Services.AddOpenApi();

// Market data: one shared, in-memory price feed that the strategies read from. Stands in for
// the Pricing service's `rate.updated` stream until the real feed exists. All three registrations
// resolve the same instance, so a tick pushed via IMarketDataReactive is visible to every strategy.
builder.Services.AddSingleton<InMemoryLatestPriceProvider>();
builder.Services.AddSingleton<ILatestPriceProvider>(sp => sp.GetRequiredService<InMemoryLatestPriceProvider>());
builder.Services.AddSingleton<IMarketDataReactive>(sp => sp.GetRequiredService<InMemoryLatestPriceProvider>());

// Strategy selection: assignments are in-memory dev seed data, to be replaced by the Cloud SQL
// StrategyAssignments table (Phase 1, item 3).
builder.Services.AddSingleton<IStrategyAssignmentRepository>(_ =>
    new InMemoryStrategyAssignmentRepository(
        new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 10),
        new StrategyAssignment("client-1", "Futures", "twap-1", "1.0", DateTimeOffset.UnixEpoch)));

// Capability-split strategy registries, keyed by StrategyId. The outer factory resolves the
// shared price provider once; the inner factories capture it. This is where new strategy
// versions are added (and canary-promoted) — the registry, not a config file.
builder.Services.AddSingleton<IReadOnlyDictionary<string, Func<IQuotingStrategy>>>(sp =>
{
    var priceProvider = sp.GetRequiredService<ILatestPriceProvider>();
    return new Dictionary<string, Func<IQuotingStrategy>>
    {
        ["mm-1"] = () => new MarketMakingStrategy("mm-1", "1.0", spread: 0.0004m, priceProvider),
        ["mm-canary"] = () => new MarketMakingStrategy("mm-1", "1.1", spread: 0.0002m, priceProvider),
    };
});

builder.Services.AddSingleton<IReadOnlyDictionary<string, Func<IExecutionStrategy>>>(sp =>
{
    var priceProvider = sp.GetRequiredService<ILatestPriceProvider>();
    return new Dictionary<string, Func<IExecutionStrategy>>
    {
        ["twap-1"] = () => new TwapExecutionStrategy("twap-1", "1.0", priceProvider),
    };
});

// Capability-split factories, each resolving (ClientId, InstrumentClass) -> assignment -> strategy.
builder.Services.AddSingleton<IQuotingStrategyFactory, QuotingStrategyFactory>();
builder.Services.AddSingleton<IExecutionStrategyFactory, ExecutionStrategyFactory>();

var app = builder.Build();

// Minimal error mapping for the MVP: the two predictable domain failures — no strategy
// assignment for this (client, instrument class), or no market data yet for this instrument —
// surface as 400 with the domain's own message instead of an opaque 500. Revisit when OMS
// and the real infrastructure bring their own exception hierarchy.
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
app.MapStrategyEngineEndpoints();

app.Run();
