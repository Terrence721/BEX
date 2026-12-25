// cspell:ignore httproute kustomization Xunit envsubst behaviour cloudbuild slnx healthz readyz
using Xunit;

namespace BEX.Integration.Tests;

/// <summary>
/// The canary promotion pipeline is half C# (deterministic bucketing — covered by
/// <see cref="CanaryPromotionTests"/>) and half deploy config: the Gateway API HTTPRoute
/// splits traffic between the stable and canary Deployments, the overlays pin the slice
/// per environment, and the prod Cloud Build pipeline validates the canary before a
/// manual promotion. Those files are declared here, not tested elsewhere, so this suite
/// asserts the routing invariants by text-matching them directly (same approach as
/// <see cref="MultiRegionFailoverTests"/> for infra/*.tf). If a route loses the canary
/// backend, a weight stops summing to 100, or the overlays drift, CI fails before merge.
/// </summary>
public class CanaryPromotionInfraTests
{
    [Fact]
    public void BaseHttpRoute_SplitsTrafficBetweenStableAndCanaryBackends()
    {
        var route = Read("k8s/base/httproute.yaml");

        // Both backends must exist; the canary backend is what the weight points at.
        Assert.Contains("name: strategy-engine-api", route);
        Assert.Contains("name: strategy-engine-api-canary", route);

        // Base ships a 90/10 split (Cloud Build envsubst overrides at deploy time),
        // and the weights must always sum to 100 — a route that leaks traffic or
        // double-counts it is invalid.
        var weights = WeightsIn(route);
        Assert.Equal(new[] { 90, 10 }, weights);
        Assert.Equal(100, weights.Sum());
    }

    [Fact]
    public void BaseHttpRoute_CanaryServiceSelectsCanaryVersion()
    {
        var route = Read("k8s/base/httproute.yaml");

        // The canary Service fronts the canary Deployment: its selector (not just its
        // labels) must match version=canary, else the route silently sends 10% of
        // traffic to the stable pods' Service.
        Assert.Contains("name: strategy-engine-api-canary", route);
        Assert.Contains(
            "selector:\n    app: strategy-engine-api\n    version: canary",
            route);
    }

    [Fact]
    public void CanaryDeployment_SingleReplica_AndHealthGated()
    {
        var canary = Read("k8s/base/deployment-api-canary.yaml");

        // One replica: the canary is a traffic slice, not a second fleet.
        Assert.Contains("replicas: 1", canary);
        Assert.Contains("version: canary", canary);

        // Placeholders are swapped per overlay (uat/prod pin it to the same image as
        // stable, so the slice only differs by build/tag).
        Assert.Contains("PLACEHOLDER_CANARY_IMAGE", canary);

        // Both probes must gate the canary out of rotation when it's unhealthy.
        // MapDefaultEndpoints maps /healthz (liveness) and /readyz (readiness)
        // unconditionally, so the probes work in every environment, not just dev.
        Assert.Contains("path: /healthz", canary);
        Assert.Contains("path: /readyz", canary);
    }

    [Theory]
    [InlineData("dev", 100, 0)]   // dev runs fully stable, no canary slice
    [InlineData("uat", 90, 10)]  // uat promotes at a 10% slice
    [InlineData("prod", 95, 5)]  // prod promotes at a 5% slice
    public void Overlay_CanarySlice_IsPinnedPerEnvironment(string env, int stable, int canaryWeight)
    {
        var overlay = Read($"k8s/overlays/{env}/kustomization.yaml");
        var weights = WeightsIn(overlay);

        // The overlay patch fully replaces the base weights (kustomize strategic-merge
        // replaces the backendRefs list), so the file must carry exactly two.
        Assert.Equal(new[] { stable, canaryWeight }, weights);

        // uat/prod also deploy the canary workload; dev runs stable only.
        if (env is "uat" or "prod")
        {
            Assert.Contains("../../base/deployment-api-canary.yaml", overlay);
            // The canary image is pinned to the same build as stable — same tag,
            // so the slice tests identical behaviour on canary pods.
            Assert.Contains("PLACEHOLDER_CANARY_IMAGE", overlay);
        }
        else
        {
            Assert.DoesNotContain("deployment-api-canary", overlay);
        }
    }

    [Fact]
    public void ProdPipeline_ValidatesCanaryBeforeManualPromotion()
    {
        var prod = Read("cloudbuild-prod.yaml");

        // Both canary deploys must exist and the validation step must wait on them.
        Assert.Contains("- id: deploy-api-prod-canary", prod);
        Assert.Contains("- id: deploy-workbench-prod-canary", prod);
        Assert.Contains("- id: canary-validation", prod);
        Assert.Contains("waitFor: [\"deploy-api-prod-canary\", \"deploy-workbench-prod-canary\"]", prod);

        // The default slice is 5%, declared in Cloud Build's own `substitutions:`
        // block. A bash-style `${_CANARY_WEIGHT:-5}` inside a step is inert: Cloud
        // Build substitutes ${_CANARY_WEIGHT} itself (to an empty string when unset)
        // before the shell ever sees the :-default, so the step would compute
        // 100 - "" and fail. Asserting the absence of that form keeps the weight
        // genuinely controllable by the trigger.
        Assert.Contains("_CANARY_WEIGHT: \"5\"", prod);
        Assert.Contains("id: set-canary-weight", prod);
        Assert.DoesNotContain("${_CANARY_WEIGHT:-", prod);

        // The pipeline must not auto-promote: after validation it pauses for approval.
        Assert.Contains("awaiting manual approval to promote to 100%", prod);

        // Finalization removes the canary entirely: the route patch sends all traffic
        // to stable and 0% to the canary backend.
        Assert.Contains("- id: finalize-canary-route", prod);
        Assert.Contains("\"name\":\"strategy-engine-api\",\"port\":80,\"weight\":100", prod);
        Assert.Contains("\"name\":\"strategy-engine-api-canary\",\"port\":80,\"weight\":0", prod);
    }

    [Fact]
    public void CanaryValidationJob_WatchesErrorRateAndRiskLimits()
    {
        var job = Read("k8s/base/canary-validation-job.yaml");

        // The job's pass/fail thresholds are injected from the pipeline, not baked in.
        Assert.Contains("ERROR_RATE_THRESHOLD", job);
        Assert.Contains("RISK_LIMIT_THRESHOLD", job);
        Assert.Contains("CANARY_DURATION_MINUTES", job);
    }

    // --- helpers -----------------------------------------------------------

    /// <summary>
    /// Extracts the <c>weight: N</c> values in file order. Gateway API backendRefs
    /// are ordered stable-first, canary-second in every BEX route file.
    /// </summary>
    private static int[] WeightsIn(string yaml)
    {
        var regex = new System.Text.RegularExpressions.Regex("weight:\\s*(\\d+)");
        return [.. regex.Matches(yaml).Select(m => int.Parse(m.Groups[1].Value))];
    }

    private static string Read(string relativePath)
    {
        var path = Path.Combine(RepoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"Expected to find {relativePath} ({path}).");
        // Normalize CRLF so multiline substring checks are host-agnostic.
        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    /// <summary>
    /// Walks up from the test binary location to the repo root (the directory that
    /// holds BEX.slnx), so the assertion works regardless of where the test host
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
