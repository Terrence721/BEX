using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BEX.Analytics.Domain;
using BEX.OMS.Domain;

namespace BEX.Integration.Tests;

/// <summary>
/// Pins the Pub/Sub wire contract that BigQuery's raw-JSON streaming ingest maps onto
/// snake_case columns in bex_analytics. A renamed or dropped [JsonPropertyName] would
/// silently drop or mis-map a column with no C# signal, so the exact camelCase key set
/// is asserted here, and the TcaEvent field set is cross-checked against the columns the
/// committed dashboard queries actually reference.
/// </summary>
public class WireContractSerializationTests
{
    [Fact]
    public void TcaEvent_SerializesToCamelCaseBigQueryColumns()
    {
        // cspell:ignore EURUSD
        var ev = new TcaEvent
        {
            TradeId = "t1",
            OrderId = "o1",
            ClientId = "client-1",
            InstrumentId = "EURUSD",
            ArrivalPrice = 1.0780m,
            ExecutionPrice = 1.0785m,
            Quantity = 1_000_000m,
            Commission = 5m,
            SlippageBps = 4.64m,
            ImplementationShortfall = 505m,
            ImplementationShortfallBps = 4.64m,
            AtUtc = DateTimeOffset.UtcNow
        };

        // The exact camelCase key set — BigQuery maps each onto a snake_case column.
        AssertExactKeys(SerializeKeys(ev), new[]
        {
            "tradeId", "orderId", "clientId", "instrumentId",
            "arrivalPrice", "executionPrice", "quantity", "commission",
            "slippageBps", "implementationShortfall", "implementationShortfallBps", "atUtc",
        });
    }

    [Fact]
    public void TradeEvent_SerializesToCamelCaseBigQueryColumns()
    {
        // cspell:ignore EURUSD
        var ev = new TradeEvent
        {
            OrderId = "order-1",
            ClientId = "client-1",
            InstrumentId = "EURUSD",
            Side = "Buy",
            Status = "New",
            Qty = 100m,
            AtUtc = DateTimeOffset.UtcNow
        };

        // Price / Commission / RejectReason are optional — null on a lifecycle
        // transition — but still part of the contract: BigQuery still creates the columns.
        AssertExactKeys(SerializeKeys(ev), new[]
        {
            "orderId", "clientId", "instrumentId", "side", "status", "qty",
            "price", "commission", "rejectReason", "atUtc",
        });
    }

    [Fact]
    public void TcaEventFields_CoverEveryColumnTheDashboardsQuery()
    {
        // The dashboards only aggregate (GROUP BY / AVG / SUM) — they cannot re-derive the
        // TCA math. So every column they reference on bex_analytics.bex_tca must exist as a
        // snake_case column produced by the TcaEvent wire contract. Compute the live column
        // set from the serialization and check both the `tca.<col>`-qualified references and
        // the bare aggregate/group columns the four committed queries use.
        var wireColumns = SerializeKeys(SampleTcaEvent())
            .Select(ToSnakeCase)
            .ToHashSet();

        // Unqualified columns the dashboard queries aggregate / group on.
        var bareColumns = new[]
        {
            "at_utc", "slippage_bps", "implementation_shortfall",
            "implementation_shortfall_bps", "commission", "quantity",
            "instrument_id", "client_id", "arrival_price",
        };
        var missingBare = bareColumns.Except(wireColumns).ToList();
        Assert.True(missingBare.Count == 0,
            "TcaEvent wire contract no longer produces dashboard column(s): " + string.Join(", ", missingBare));

        var files = new[]
        {
            "tca_by_client.sql", "tca_by_instrument.sql",
            "tca_daily_trend.sql", "strategy_performance_by_client.sql",
        };

        foreach (var file in files)
        {
            var sql = ReadDashboardFile(file);
            // Qualified references: every `tca.<column>` must map to a live wire column.
            // cspell:ignore btca
            var qualified = Regex.Matches(sql, @"\btca\.([a-z_]+)")
                .Select(m => m.Groups[1].Value)
                .ToHashSet();
            var missingQualified = qualified.Except(wireColumns).ToList();
            Assert.True(missingQualified.Count == 0,
                $"{file} references bex_tca column(s) the TcaEvent wire contract no longer produces: "
                + string.Join(", ", missingQualified));
        }
    }

    // --- helpers (mirroring TcaDashboardTests) ---

    private static TcaEvent SampleTcaEvent() => new()
    {
        TradeId = "t",
        OrderId = "o",
        ClientId = "c",
        InstrumentId = "i",
        ArrivalPrice = 1m,
        ExecutionPrice = 1m,
        Quantity = 1m,
        Commission = 1m,
        SlippageBps = 1m,
        ImplementationShortfall = 1m,
        ImplementationShortfallBps = 1m,
        AtUtc = DateTimeOffset.UtcNow
    };

    private static List<string> SerializeKeys<T>(T value)
    {
        var json = JsonSerializer.Serialize(value);
        return JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name).ToList();
    }

    /// <summary>Asserts two collections hold the same elements as sets (order-insensitive).</summary>
    private static void AssertExactKeys(IEnumerable<string> actual, string[] expected)
    {
        var actualSet = actual.ToHashSet();
        var expectedSet = expected.ToHashSet();
        Assert.True(!actualSet.Except(expectedSet).Any(),
            "Wire contract has unexpected key(s): " + string.Join(", ", actualSet.Except(expectedSet)));
        Assert.True(!expectedSet.Except(actualSet).Any(),
            "Wire contract is missing key(s): " + string.Join(", ", expectedSet.Except(actualSet)));
    }

    private static string ToSnakeCase(string camel)
    {
        var sb = new StringBuilder(camel.Length + 4);
        for (int i = 0; i < camel.Length; i++)
        {
            var c = camel[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLower(c));
        }
        return sb.ToString();
    }

    private static string ReadDashboardFile(string fileName)
    {
        var path = Path.Combine(RepoRoot, "dashboards", fileName);
        Assert.True(File.Exists(path), $"Expected to find {fileName} under dashboards/ ({path}).");
        return File.ReadAllText(path);
    }

    // cspell:ignore slnx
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
