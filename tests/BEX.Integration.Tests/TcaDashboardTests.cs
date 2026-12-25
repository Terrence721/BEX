using BEX.Analytics.Application;
using BEX.Analytics.Domain;
using BEX.Analytics.Infrastructure.Publishers;
using BEX.Integration.Tests.InMemory;

namespace BEX.Integration.Tests;

/// <summary>
/// Phase 6.4 Looker Studio TCA + strategy-performance dashboards. The load-bearing
/// halves are asserted here, neither of which stands up GCP:
///   1. The C# producer — TcaService streams a TcaEvent into the (in-memory)
///      publisher on every recorded fill, and TcaEvent.From carries the TCA math
///      pre-computed so the BigQuery dashboards only aggregate.
///   2. The Terraform + dashboard data access — the bex-tca-events topic with the
///      topic-scoped publisher grant, the dataset-scoped dataViewer grant for the
///      bex-analytics service account (the Looker Studio connection's principal),
///      and the version-controlled dashboard SQL under dashboards/ that reads
///      bex_analytics.
/// </summary>
public class TcaDashboardTests
{
    // --- The C# producer ---

    [Fact]
    public async Task TcaService_PublishesATcaEventForEachRecordedFill()
    {
        var repo = new InMemoryTcaRepository();
        var publisher = new InMemoryTcaEventPublisher();
        var service = new TcaService(repo, publisher);

        await service.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);
        await service.RecordAsync("t2", "o2", "client-2", "EURUSD", 1.0780m, 1.0775m, 500_000m, 2m, TestContext.Current.CancellationToken);

        Assert.Equal(2, publisher.Published.Count);
        Assert.All(publisher.Published, e => Assert.Equal("EURUSD", e.InstrumentId));
        Assert.Equal(new[] { "client-1", "client-2" }, publisher.Published.Select(e => e.ClientId).ToArray());
        // The fills still land in the repository — publishing is a side channel.
        Assert.Equal(2, repo.GetAll().Count);
    }

    [Fact]
    public async Task TcaService_WithoutAPublisher_StillRecordsFills()
    {
        // The publisher is an optional dependency: the pre-6.4 constructor shape
        // (no publisher, as TcaFlowTests builds it) still records and simply emits
        // nothing.
        var repo = new InMemoryTcaRepository();
        var service = new TcaService(repo);

        var record = await service.RecordAsync("t1", "o1", "client-1", "EURUSD", 1.0780m, 1.0785m, 1_000_000m, 5m, TestContext.Current.CancellationToken);

        Assert.Equal(505m, record.ImplementationShortfall);
        Assert.Single(repo.GetAll());
    }

    [Fact]
    public void TcaEvent_FromTcaRecord_MapsThePubSubWireContract()
    {
        // cspell:ignore GBPUSD
        var record = new TcaRecord(
            "t1", "o1", "client-1", "GBPUSD",
            ArrivalPrice: 2.0000m, ExecutionPrice: 2.0010m,
            Quantity: 1_000_000m, Commission: 25m,
            ExecutedAtUtc: DateTimeOffset.UtcNow);

        var ev = TcaEvent.From(record);

        Assert.Equal("t1", ev.TradeId);
        Assert.Equal("o1", ev.OrderId);
        Assert.Equal("client-1", ev.ClientId);
        Assert.Equal("GBPUSD", ev.InstrumentId);
        // The TCA math arrives pre-computed — the dashboards only GROUP BY / AVG / SUM.
        Assert.Equal(0.0010m, ev.ExecutionPrice - ev.ArrivalPrice);
        Assert.Equal(5m, ev.SlippageBps);                    // 0.001 / 2.0 × 10000
        Assert.Equal(1025m, ev.ImplementationShortfall);      // 0.001 × 1e6 + 25
        Assert.Equal(5.125m, ev.ImplementationShortfallBps);  // 1025 / 2e6 × 10000
        Assert.Equal(record.ExecutedAt, ev.AtUtc);
    }

    // --- Terraform invariants (asserted against infra/looker-dashboards.tf) ---

    [Fact]
    public void LookerDashboards_TcaTopicCarriesThePublisherGrant()
    {
        var tf = ReadTerraform("looker-dashboards.tf");

        // The Analytics service publishes TCA events into a dedicated topic; a
        // managed BigQuery streaming destination (created in the BigQuery console,
        // mirroring Phase 6.3) drains it into bex_analytics.
        Assert.Contains("google_pubsub_topic\" \"bex_tca_events\"", tf);
        Assert.Contains("= \"bex-tca-events\"", tf);

        // The bex-analytics service account holds a topic-scoped publisher grant.
        Assert.Contains("google_pubsub_topic_iam_member\" \"bex_analytics_tca_topic_publisher\"", tf);
        Assert.Contains("= \"roles/pubsub.publisher\"", tf);
    }

    [Fact]
    public void LookerDashboards_DatasetDataViewerGrantLetsTheConnectionRead()
    {
        var tf = ReadTerraform("looker-dashboards.tf");

        // The Looker Studio connection signs in as the bex-analytics service
        // account; a dataset-scoped dataViewer grant (not project-wide) is what
        // lets it read the streamed events.
        Assert.Contains("google_bigquery_dataset_iam_member\" \"bex_analytics_data_viewer\"", tf);
        Assert.Contains("= \"roles/bigquery.dataViewer\"", tf);
        // The grant is scoped to the bex_analytics dataset created in Phase 6.3.
        Assert.Contains("google_bigquery_dataset.bex_analytics.dataset_id", tf);
    }

    [Fact]
    public void LookerDashboards_TcaEventsTopicIsExposedAsAnOutput()
    {
        var tf = ReadTerraform("outputs.tf");

        Assert.Contains("\"tca_events_topic\"", tf);
        Assert.Contains("google_pubsub_topic.bex_tca_events.name", tf);
    }

    // --- The version-controlled dashboard query model (dashboards/) ---

    [Fact]
    public void DashboardSql_QueriesReadTheStreamedTcaTable()
    {
        // cSpell:ignore bigquery
        var tcaByClient = ReadDashboardFile("tca_by_client.sql");
        var tcaByInstrument = ReadDashboardFile("tca_by_instrument.sql");
        var dailyTrend = ReadDashboardFile("tca_daily_trend.sql");
        var strategyPerformance = ReadDashboardFile("strategy_performance_by_client.sql");

        // Every panel-group query reads the streamed TCA table.
        Assert.Contains("bex_analytics.bex_tca", tcaByClient);
        Assert.Contains("bex_analytics.bex_tca", tcaByInstrument);
        Assert.Contains("bex_analytics.bex_tca", dailyTrend);
        Assert.Contains("bex_analytics.bex_tca", strategyPerformance);

        // The TCA dashboards group cost by client, by instrument, and over time;
        // strategy performance measures execution quality against the arrival notional.
        Assert.Contains("GROUP BY client_id", tcaByClient);
        Assert.Contains("GROUP BY instrument_id", tcaByInstrument);
        Assert.Contains("DATE(at_utc)", dailyTrend);
        Assert.Contains("shortfall_bps_of_notional", strategyPerformance);
    }

    [Fact]
    public void DashboardReadme_DocumentsTheLookerStudioWiring()
    {
        var readme = ReadDashboardFile("README.md");

        // cSpell:ignore bigquery
        Assert.Contains("Looker Studio", readme);
        Assert.Contains("bex_analytics", readme);
        // The pinned Terraform provider has no Looker Studio resources — the
        // dashboards are wired up by pointing them at the committed SQL.
        Assert.Contains("bex-tca-events", readme);
    }

    // --- helpers (self-contained, mirroring AnalyticsStreamingTests) ---

    private static string ReadTerraform(string fileName)
    {
        var path = Path.Combine(RepoRoot, "infra", fileName);
        Assert.True(File.Exists(path), $"Expected to find {fileName} under infra/ ({path}).");
        return File.ReadAllText(path);
    }

    private static string ReadDashboardFile(string fileName)
    {
        var path = Path.Combine(RepoRoot, "dashboards", fileName);
        Assert.True(File.Exists(path), $"Expected to find {fileName} under dashboards/ ({path}).");
        return File.ReadAllText(path);
    }

    // cspell:ignore slnx
    /// <summary>
    /// Walks up from the test binary location to the repo root (the directory that
    /// holds BEX.slnx), so the assertions work regardless of where the test host
    /// runs from.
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
