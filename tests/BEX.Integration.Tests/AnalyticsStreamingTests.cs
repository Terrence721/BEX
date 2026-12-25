using BEX.OMS.Application;
using BEX.OMS.Domain;
using BEX.OMS.Infrastructure.Publishers;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 6.3 analytics event backbone. Two halves are asserted here, neither of which
/// stands up GCP:
///   1. The Terraform invariants — a Pub/Sub topic the OMS publishes into, a managed
///      streaming subscription, and a managed BigQuery destination that ingests the raw
///      JSON TradeEvent contract into bex_analytics (same-day TCA queries, no batch job).
///   2. The C# producer — OrderService emits a TradeEvent into the (in-memory) publisher
///      on every order-lifecycle transition, and TradeEvent.From maps an ExecutionReport
///      onto the Pub/Sub wire contract.
/// </summary>
public class AnalyticsStreamingTests
{
    // --- Terraform invariants (asserted against infra/analytics-streaming.tf) ---

    [Fact]
    public void AnalyticsStreaming_PubSubTopicFeedsBigQueryStreamingDestination()
    {
        var tf = ReadTerraform("analytics-streaming.tf");

        // OMS publishes trade events into a dedicated Pub/Sub topic.
        Assert.Contains("google_pubsub_topic\" \"bex_trade_events\"", tf);
        Assert.Contains("= \"bex-trade-events\"", tf);

        // A managed streaming subscription drains the topic — the destination owns delivery.
        Assert.Contains("google_pubsub_subscription\" \"bex_trade_events_streaming\"", tf);
        Assert.Contains("enable_exact_once_delivery", tf);

        // The managed BigQuery destination ingests the raw JSON TradeEvent contract same-day.
        Assert.Contains("google_bigquery_subscription\" \"bex_trade_events\"", tf);
        Assert.Contains("input_format = \"JSON\"", tf);
    }

    [Fact]
    public void AnalyticsStreaming_BigQueryDatasetHoldsTheStreamingEvents()
    {
        var tf = ReadTerraform("analytics-streaming.tf");

        Assert.Contains("google_bigquery_dataset\" \"bex_analytics\"", tf);
        Assert.Contains("= \"bex_analytics\"", tf);
    }

    [Fact]
    public void AnalyticsStreaming_OmsServiceAccountHoldsTheTopicPublisherGrant()
    {
        var tf = ReadTerraform("analytics-streaming.tf");

        // A dedicated service account carries a topic-scoped publisher grant so the OMS
        // pod's workload-identity account can publish trade events.
        Assert.Contains("google_service_account\" \"bex_analytics\"", tf);
        Assert.Contains("google_pubsub_topic_iam_member\" \"bex_analytics_topic_publisher\"", tf);
        Assert.Contains("= \"roles/pubsub.publisher\"", tf);
    }

    // --- The C# producer ---

    [Fact]
    public async Task OrderService_PublishesATradeEventForEachOrderLifecycleTransition()
    {
        var orderRepo = new InMemoryOrderRepository();
        var reportRepo = new InMemoryExecutionReportRepository();
        var publisher = new InMemoryTradeEventPublisher();
        var orders = new OrderService(orderRepo, reportRepo, publisher);

        // cspell:ignore EURUSD
        var order = new Order("order-1", "client-1", "EURUSD", OrderSide.Buy, 100m);

        await orders.SubmitOrderAsync(order, TestContext.Current.CancellationToken);
        await orders.ReplaceOrderAsync("order-1", 200m, 1.08m, TestContext.Current.CancellationToken);
        await orders.CancelOrderAsync("order-1", TestContext.Current.CancellationToken);

        Assert.Equal(3, publisher.Published.Count);
        Assert.All(publisher.Published, e =>
        {
            Assert.Equal("order-1", e.OrderId);
            Assert.Equal("client-1", e.ClientId);
            Assert.Equal("EURUSD", e.InstrumentId);
            Assert.Equal("Buy", e.Side);
        });
        Assert.Equal(new[] { "New", "PendingReplace", "Cancelled" },
            publisher.Published.Select(e => e.Status).ToArray());
    }

    [Fact]
    public async Task OrderService_WithoutAPublisher_EmitsNoTradeEvents()
    {
        // The publisher is an optional dependency: the pre-6.3 constructor shape (no
        // publisher) still works and simply emits nothing.
        var orderRepo = new InMemoryOrderRepository();
        var reportRepo = new InMemoryExecutionReportRepository();
        var orders = new OrderService(orderRepo, reportRepo);

        // cspell:ignore GBPUSD
        var order = new Order("order-2", "client-2", "GBPUSD", OrderSide.Sell, 50m);
        await orders.SubmitOrderAsync(order, TestContext.Current.CancellationToken);

        Assert.NotNull(orderRepo.GetById("order-2"));
        Assert.NotNull(reportRepo.GetLatestByOrderId("order-2"));
    }

    [Fact]
    public void TradeEvent_FromExecutionReport_MapsThePubSubWireContract()
    {
        // cspell:ignore USDJPY
        var report = new ExecutionReport(
            OrderId: "order-3",
            ClientId: "client-3",
            InstrumentId: "USDJPY",
            Side: OrderSide.Sell,
            Type: OrderType.Limit,
            TimeInForce: TimeInForce.GTC,
            Qty: 500m,
            LimitPrice: 148.2m,
            Status: OrderStatus.New,
            LeavesQty: 500m,
            CumQty: 0m,
            AvgPx: 148.15m,
            LastPx: 148.15m,
            LastQty: 100m,
            ExecutionId: "exec-1",
            RejectReason: null,
            TransactTime: DateTimeOffset.UtcNow);

        var ev = TradeEvent.From(report);

        Assert.Equal("order-3", ev.OrderId);
        Assert.Equal("client-3", ev.ClientId);
        Assert.Equal("USDJPY", ev.InstrumentId);
        Assert.Equal("Sell", ev.Side);
        Assert.Equal("New", ev.Status);
        Assert.Equal(500m, ev.Qty);      // CumQty is 0, so the open Qty is carried
        Assert.Equal(148.15m, ev.Price); // average price when one is present
        Assert.Null(ev.RejectReason);
    }

    // --- helpers (self-contained, mirroring MultiRegionFailoverTests) ---

    private static string ReadTerraform(string fileName)
    {
        var path = Path.Combine(RepoRoot, "infra", fileName);
        Assert.True(File.Exists(path), $"Expected to find {fileName} under infra/ ({path}).");
        return File.ReadAllText(path);
    }

    // cspell:ignore slnx
    /// <summary>
    /// Walks up from the test binary location to the repo root (the directory that holds
    /// BEX.slnx), so the assertion works regardless of where the test host runs from.
    /// </summary>
    private static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !dir.EnumerateFileSystemInfos("BEX.slnx").Any())
            {
                dir = dir.Parent;
            }

            return dir?.FullName
                   ?? throw new DirectoryNotFoundException(
                       "Could not locate the BEX repo root (BEX.slnx) walking up from " + AppContext.BaseDirectory);
        }
    }
}
