using System.Text.Json.Serialization;
using BEX.StrategyEngine.Api;
using BEX.StrategyEngine.Domain;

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

// Market data: one shared, in-memory price feed that the strategies read from. Stands in for
// the Pricing service's `rate.updated` stream until the real feed exists. The provider is
// constructed once here and seeded with opening ticks, then THAT same instance is registered
// as all three services — so a tick pushed via IMarketDataReactive is visible to every strategy
// (and the strategies see the seeds). Registering it via AddSingleton with a BuildServiceProvider
// resolve would seed a throwaway instance, leaving the live provider empty.
var priceProvider = new InMemoryLatestPriceProvider();
var open = new DateTimeOffset(2026, 1, 2, 7, 0, 0, TimeSpan.Zero);
// cspell:ignore EURUSD GBPUSD USDJPY
priceProvider.OnMarketDataUpdate(new Tick("EURUSD", 1.17995m, 1.18005m, open));
priceProvider.OnMarketDataUpdate(new Tick("USDJPY", 157.24m, 157.26m, open));
priceProvider.OnMarketDataUpdate(new Tick("GBPUSD", 1.28400m, 1.28420m, open));
builder.Services.AddSingleton<InMemoryLatestPriceProvider>(priceProvider);
builder.Services.AddSingleton<ILatestPriceProvider>(priceProvider);
builder.Services.AddSingleton<IMarketDataReactive>(priceProvider);

// SignalR: real-time price streaming hub for the internal workbench WebSocket layer.
// Connected clients receive every market-data update as it arrives (via IMarketDataReactive),
// so the blotter can update incrementally (only changed rows) without a full re-render.
builder.Services.AddSignalR();

// Strategy selection: assignments are in-memory dev seed data, to be replaced by the Cloud SQL
// StrategyAssignments table (Phase 1, item 3).
builder.Services.AddSingleton<IStrategyAssignmentRepository>(_ =>
    new InMemoryStrategyAssignmentRepository(
        new StrategyAssignment("client-1", "Spot", "mm-1", "1.0", DateTimeOffset.UnixEpoch, "mm-canary", "1.1", 10),
        // cspell:ignore twap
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
// cspell:ignore pricehub
app.MapHub<PriceHub>("/api/pricehub");

app.MapDefaultEndpoints();

app.Run();
