# ADR-0001: Multi-region active/active evaluation

**Status:** Proposed (Phase 4.1)
**Date:** 2026-12-22

## Context
Phase 2 added a DR region (us-east1) with a Cloud SQL *read replica* and a failover GKE cluster — cold-standby, RTO minutes-to-hours, RPO bounded by replication lag. Phase 4 asks whether to promote this to active/active: both regions serving traffic simultaneously, with cross-region writes.

## Decision
Evaluate active/active with **eventual consistency + leader-per-shard** rather than strong global consistency, because:

1. The strategy engine's hot path (quoting, execution) is region-local state (in-memory price, per-client strategy assignment). Cross-region strong consistency on every quote would blow the single-digit-ms latency budget.
2. Order/trade booking state is append-only-ish and idempotent-keyed by ClOrdId; conflicts are rare and resolvable by last-write-wins with audit.
3. Cloud SQL cross-region synchronous replication (Spanner) would force a rewrite of the data layer and is out of scope for this phase.

## Consequences
- **Routing:** Global HTTP(S) Load Balancer with backend services in both regions, health-check driven failover. Latency-based ( proximity ) routing when both healthy.
- **Data:** Primary Cloud SQL instance stays in us-central1; DR replica promoted to a *failover target* (writable on promotion) — not a second primary. Cross-region writes go to primary; DR serves reads + failover. True active/active DB is deferred (Spanner evaluation tracked separately).
- **Conflict resolution:** ClOrdId idempotency keys + audit log; no multi-master writes.
- **RTO/RPO targets:** RTO < 5 min (GKE failover + SQL promotion), RPO < 30 s (replication lag alert threshold).
- **Monitoring:** replication lag, cross-region latency, backend health, failover events.

## Alternatives considered
- Spanner (strong consistency, higher cost, rewrite) — deferred.
- Stay active/passive (current) — rejected: doesn't meet Phase 4 availability goal.

## Implementation (Phase 4.1)
- `infra/active-active.tf`: global LB, second active backend, health checks, alerting policy.
- Promote DR replica config to failover target.
- K8s: multi-region Gateway.
