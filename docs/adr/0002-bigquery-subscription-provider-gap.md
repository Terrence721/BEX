# ADR-0002: BigQuery streaming destination is console-created, not Terraform-managed

**Status:** Accepted (Phase 6.3/6.4)
**Date:** 2026-12-23

## Context
Phase 6.3 added the Pub/Sub → BigQuery streaming backbone in `infra/analytics-streaming.tf`, including a `google_bigquery_subscription.bex_trade_events` resource that would wire the `bex-trade-events` Pub/Sub topic directly into the `bex_analytics` BigQuery dataset as a managed streaming sink (`bex_trades` table).

The Terraform Google provider is pinned at `hashicorp/google ~> 6.0`, locked at **6.50.0** in `infra/.terraform.lock.hcl`. Version 6.50.0 does **not** expose a `google_bigquery_subscription` resource type (confirmed against the provider source tree: `resource_bigquery_subscription.go` is absent). The provider also lacks `google_lookerservice_connection` / `google_lookerservice_dashboard` resources, so the Looker Studio dashboards cannot be provisioned from Terraform either.

## Decision
Leave `infra/analytics-streaming.tf` as-is for the Terraform-managed surface (topic, streaming subscription placeholder, dataset, IAM grants) and create the BigQuery streaming destination (`bex_analytics.bex_trades` table via the `bex-trade-events-streaming` subscription) manually in the GCP BigQuery console. The Looker Studio TCA / strategy-performance dashboards are then wired against `dashboards/*.sql` reading `bex_analytics.bex_tca` (TCA events, per Phase 6.4's `infra/looker-dashboards.tf`) and `bex_analytics.bex_trades` (trade events, per Phase 6.3).

`google_bigquery_subscription` is retained as a documented Terraform placeholder with `depends_on` on the streaming subscription so the intent is version-controlled and reviewable; it is not applied. When the provider is upgraded to a version that includes `google_bigquery_subscription`, the resource can be un-commented / applied and the console-created destination can be adopted into state via `terraform import`.

## Consequences
- **Positive:** No blocker on Phase 6.3 / 6.4; streaming backbone and dashboards proceed end-to-end with a console-created BigQuery destination.
- **Negative:** The BigQuery destination table / subscription wiring is not fully captured in Terraform state — drift between `infra/analytics-streaming.tf` and the live BigQuery subscription is possible until the provider supports the resource or the destination is imported.
- The OMS GKE pod-service-account (item #13 workload-identity pipeline) still lands the topic-scoped `roles/pubsub.publisher` grant via Terraform; only the BigQuery destination side is console-created.

## Alternatives considered
- **Upgrade the provider** to a version with `google_bigquery_subscription` — rejected: provider upgrades are a separate, tested concern (lock file, potential breaking changes) and out of scope for Phase 6.
- **Remove the resource entirely** — rejected: keeping it version-controlled preserves the design intent and makes future adoption a one-line change.
- **Keep as-is (console-created destination)** — accepted: unblocks Phase 6 now, deferring full Terraform management to a provider-upgrade follow-up.

## Implementation (Phase 6.3 / 6.4)
- `infra/analytics-streaming.tf`: topic + streaming subscription + dataset + IAM grants remain; `google_bigquery_subscription.bex_trade_events` retained as documentation of intended wiring.
- BigQuery console: create `bex_trades` streaming destination from `bex-trade-events-streaming`, input format JSON, TTL 30 days.
- Looker Studio console: connect to `bex_analytics`, wire dashboards to `dashboards/*.sql`.
