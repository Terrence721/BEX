// cspell:disable-next-line
using Xunit;

namespace BEX.Integration.Tests;

/// <summary>
/// Multi-region active/active failover (Phase 4.1) is declared in Terraform, not C#, so this
/// suite asserts the failover invariants directly against the infra/ config rather than
/// standing up GCP: the DR Cloud SQL replica is a promoted failover target, a global
/// EXTERNAL_MANAGED load balancer fronts both GKE backends, and replication-lag is
/// alerted. If the config regresses, this test fails in CI.
/// </summary>
public class MultiRegionFailoverTests
{
    [Fact]
    public void DrSqlReplica_IsPromotableFailoverTarget()
    {
        var dr = ReadTerraform("dr.tf");

        Assert.Contains("google_sql_database_instance\" \"bex_replica\"", dr);
        Assert.Contains("failover_target = true", dr);
        Assert.Contains("master_instance_name = google_sql_database_instance.bex.name", dr);
    }

    [Fact]
    public void GlobalLoadBalancer_FrontsBothPrimaryAndDrBackends()
    {
        var active = ReadTerraform("active-active.tf");

        // A global forwarding rule (EXTERNAL_MANAGED) is the cross-region entry point.
        Assert.Contains("google_compute_global_forwarding_rule\" \"bex\"", active);
        Assert.Contains("load_balancing_scheme = \"EXTERNAL_MANAGED\"", active);

        // Both regional backends attach to the same health check and LB scheme.
        Assert.Contains("google_compute_backend_service\" \"bex_primary\"", active);
        Assert.Contains("google_compute_backend_service\" \"bex_dr\"", active);
        Assert.Contains("google_compute_health_check\" \"bex_backend\"", active);
        // cspell:disable-next-line
        Assert.Contains("healthz", active);
    }

    [Fact]
    public void Monitoring_AlertsOnReplicationLagExceedingThirtySeconds()
    {
        var active = ReadTerraform("active-active.tf");

        Assert.Contains("google_monitoring_alert_policy\" \"sql_replication_lag\"", active);
        Assert.Contains("replication/replica_lag", active);
        Assert.Contains("threshold_value = 30", active);
    }

    // --- helpers -----------------------------------------------------------

    private static string ReadTerraform(string fileName)
    {
        var path = Path.Combine(RepoRoot, "infra", fileName);
        Assert.True(File.Exists(path), $"Expected to find {fileName} under infra/ ({path}).");
        return File.ReadAllText(path);
    }

    /// <summary>
    /// Walks up from the test binary location to the repo root (the directory that holds
    /// cspell:disable-next-line
    /// BEX.slnx), so the assertion works regardless of where the test host runs from.
    /// </summary>
    private static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            // cspell:disable-next-line
            while (dir is not null && !dir.EnumerateFileSystemInfos("BEX.slnx").Any())
            {
                dir = dir.Parent;
            }

            return dir?.FullName
                   ?? throw new DirectoryNotFoundException(
                       // cspell:disable-next-line
                       "Could not locate the BEX repo root (BEX.slnx) walking up from " + AppContext.BaseDirectory);
        }
    }
}
