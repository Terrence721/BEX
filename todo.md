# 📝 TODO

**Last Updated:** December 23, 2026 (Phase 6.4 Looker Studio TCA dashboards done (#153); 6.1–6.4 done)

**Phase 1 — MVP:** All 6 items complete (Strategy Engine Domain + Api, Cloud SQL schema/migrations, React workbench, Terraform base, CI/CD pipeline, OMS/Risk/Pricing scaffolds). .NET 11.0 build clean, 56/56 tests passing across all projects.

**Phases 2-5:** All complete and merged.

| # | Item | Status |
| - | - | - |
| 7 | Phase 2 — Strategy breadth: SOR, hedging, netting strategies **done** (#131); DR region **done** (Terraform DR subnet + private GKE cluster + Cloud SQL read replica, #132); partner portal in sandbox **done** (React SPA, #135) | **Done** |
| 8 | Phase 3 — Third-party GA: Apigee production tier, FIX connectivity, full strategy catalog (VWAP, Iceberg, LastLook), canary strategy promotion | **Done** |
| 9 | Phase 4 — Scale: multi-region active/active evaluation, corporate hedging programs, expanded partner tiering | **Done** |
| 10 | Phase 5 — Risk & pricing completeness (5.1–5.5) + Apigee partner-tier reconciliation | **Done** |
| 11 | Phase 6 — TCA / analytics: `Analytics` bounded context **done** (#150, Phase 6.1); workbench TCA tab **done** (#151, Phase 6.2); Pub/Sub → BigQuery streaming **done** (#152, Phase 6.3); Looker Studio TCA + strategy-performance dashboards **done** (#153, Phase 6.4) | **Done** |

---

## ✅ Done — Phase 4.1 Multi-region active/active evaluation
- `docs/adr/0001-active-active.md`: ADR for eventual-consistency + leader-per-shard decision
- `infra/dr.tf`: DR Cloud SQL replica promoted to failover target (`failover_target=true`)
- `infra/active-active.tf`: global HTTP(S) LB fronting both regions + health checks + Cloud Monitoring alerts (replication lag >30s, backend unhealthy)
- PR #145 merged: `feat(infra): multi-region active/active evaluation scaffold (Phase 4.1)`

## ✅ Done — Phase 4.2 Corporate hedging programs
- `src/StrategyEngine/StrategyEngine.Domain/CorporateHedgingStrategy.cs`: layered forwards against client exposure plan
- `src/StrategyEngine/StrategyEngine.Domain/NettingHedgeStrategy.cs`: aggregates net exposure across client orders within rolling window
- `tests/StrategyEngine.Domain.Tests/CorporateHedgingStrategyTests.csx`: 2 tests (buy/sell at conservative prices)
- `tests/StrategyEngine.Domain.Tests/NettingHedgeStrategyTests.csx`: 2 tests (buy/sell at netting-adjusted prices)
- All 56 tests pass (13 original + 44 from prior phases + 4 new)
- PR #146 merged: `feat(strategy): corporate hedging strategies (Phase 4.2)`

## ✅ Done — Phase 4.3 Expanded partner tiering
- `apigee/proxies/strategy-engine/apiproxy/policies/RateLimit.xml`: tier-based quotas (bronze=1000/min, silver=5000/min, gold=20000/min) with OverrideCategories
- `apigee/proxies/strategy-engine/apiproxy/policies/SetPartnerTier.js`: reads `X-Partner-Tier` header, sets appropriate quota count
- PR #147 merged: `feat(apigee): expanded partner tiering with Bronze/Silver/Gold quotas (Phase 4.3)`

---

## ✅ Done — Phase 5.1 Client Onboarding & Corporate Type
- `src/OMS/OMS.Domain/OrderStatus.cs`: added `ClientType` enum (Institutional, Corporate, Retail)
- `src/OMS/OMS.Domain/Client.cs`: new `Client` record with clientId, name, type, countryCode, taxId, isActive, onboardedAt
- `src/OMS/OMS.Domain/IOrderRepository.cs`: added `IClientRepository` interface
- `src/OMS/OMS.Infrastructure/Repositories/InMemoryClientRepository.cs`: in-memory client repository implementation
- `src/OMS/OMS.Infrastructure/DependencyInjection.cs`: registered `IClientRepository` → `InMemoryClientRepository`
- `src/OMS/OMS.Application/IClientService.cs`: client service interface (onboard, get, update, getByType)
- `src/OMS/OMS.Application/ClientService.cs`: client service implementation
- `src/OMS/OMS.Application/DependencyInjection.cs`: registered `IClientService` → `ClientService`
- `src/OMS/OMS.Api/OmsEndpoints.cs`: client endpoints (POST/GET/PUT /api/oms/clients, GET /api/oms/clients?type=)
- `tests/OMS.Domain.Tests/ClientTests.cs`: 4 tests for Client entity and ClientType enum
- All 8 OMS.Domain tests pass; OMS.Domain, OMS.Application, OMS.Api all build clean

## ✅ Done — Phase 5.2 OMS Risk & Pricing Completeness
- `src/Risk/Risk.Domain/BaselIIICapital.cs`: Basel III capital calculation record (RWA = EAD × risk weight, Required Capital = RWA × 8%) + `BaselIIIRiskWeights` static class
- `src/Risk/Risk.Domain/RiskBreach.cs`: `RiskBreach` record + `RiskSeverity` enum + `IRiskBreachRepository` interface
- `src/Risk/Risk.Application/IRiskService.cs`: added `CalculateCapitalAsync`, `GetRiskBreachesByClientAsync`, `GetRiskBreachesBySeverityAsync`, `GetUnacknowledgedRiskBreachesAsync`, `AcknowledgeRiskBreachAsync`
- `src/Risk/Risk.Application/RiskService.cs`: implemented capital calculation and breach alert methods
- `src/Risk/Risk.Infrastructure/DependencyInjection.cs`: registered `SqlRiskBreachRepository`
- `src/Risk/Risk.Infrastructure/Repositories/SqlRiskBreachRepository.cs`: SQL Server implementation of `IRiskBreachRepository`
- `src/Risk/Risk.Api/RiskEndpoints.cs`: added `/api/risk/capital` (POST), `/api/risk/breaches/unacknowledged` (GET), `/api/risk/breaches/client/{clientId}` (GET), `/api/risk/breaches/severity/{severity}` (GET), `/api/risk/breaches/{breachId}/acknowledge` (POST)
- `tests/Risk.Domain.Tests/RiskTests.cs`: 6 new tests (Basel III capital, RWA/required capital, risk weight bands, risk breach creation, immutability)
- Full solution builds clean (0 warnings, 0 errors); all 80 tests pass

## ✅ Done — Phase 5.3 Full-Stack Workbench Enhancement
- `ui/workbench/src/components/RiskBreaches.tsx`: risk breach monitor tab (add/query/acknowledge) wired into the workbench
- `ui/workbench/src/App.tsx`: tab navigation extended for the breach monitor view
- PR #147 merged: `feat(risk,oms): Phase 5 — risk & pricing completeness (5.1–5.5)`

## ✅ Done — Phase 5.4 End-to-End Integration Tests
- `tests/BEX.Integration.Tests/` (new project): 21 hermetic, in-process tests driving the real application-layer services against in-memory repository doubles
- `OrderFlowTests`: quote → submit → execute → pre-trade risk check → cancel, with persistence assertions
- `CanaryPromotionTests`: weight-100/weight-0 routing + per-client determinism
- `ClientOnboardingTests`: 5.1 tier classification and type-scoped listing
- `RiskCapitalAndBreachTests`: 5.2 Basel III capital math + breach lifecycle
- `MultiRegionFailoverTests`: 4.1 Terraform invariants asserted against `infra/*.tf`

## ✅ Done — Phase 5.5 Documentation & Polish
- Clean solution build: 0 warnings / 0 errors
- Full test suite green: 101/101 across all five test projects
- `.vscode/settings.json` intentionally untracked and excluded from all commits

## ✅ Done — Phase 4.3 Apigee reconciliation (PR #148)
- `apigee/.../RateLimit.xml` + `SetPartnerTier.js` brought onto `main` (Bronze/Silver/Gold quotas aligned with OMS `ClientType`)

---

## ✅ Done — Phase 6.1 TCA / Analytics bounded context
- `src/Analytics/Analytics.Domain/TcaRecord.cs`: `TcaRecord` (slippage, slippage-bps, implementation shortfall, shortfall-bps) + `TcaSummary` + `ITcaRepository`
- `src/Analytics/Analytics.Application/`: `ITcaService`/`TcaService` (record + per-client/instrument summaries) + DI
- `src/Analytics/Analytics.Infrastructure/`: `InMemoryTcaRepository` + DI
- `src/Analytics/Analytics.Api/`: `POST /api/analytics/tca`, `GET /api/analytics/tca/client/{clientId}`, `GET .../client/{clientId}/summary`, `GET .../instrument/{instrumentId}/summary`
- `tests/Analytics.Domain.Tests/TcaTests.cs`: 3 domain/service tests
- `tests/BEX.Integration.Tests/TcaFlowTests.cs` + `InMemoryTcaRepository`: 3 integration tests (recording, aggregation, client filtering)
- Solution registered in `BEX.slnx`; full build clean; 107/107 tests passing across all six test projects
- PR #150 merged: `feat(analytics): TCA bounded context with recording, summaries and API (Phase 6.1)`

## ✅ Done — Phase 6.2 Workbench TCA tab
- `ui/workbench/src/components/TcaMetrics.tsx`: per-client TCA monitor — records table (time, trade, instrument, arrival/exec, slippage bps, shortfall, commission) with instrument filter, summary block (avg slippage bps, totals, trade count), and a "Record fill" push form (mirrors the Blotter form + RiskBreaches table pattern)
- `ui/workbench/src/api.ts`: `recordTca` / `getTcaByClient` / `getTcaSummaryByClient` / `getTcaSummaryByInstrument` against the Analytics.Api endpoints
- `ui/workbench/src/types.ts`: `TcaRecord` / `TcaSummary` / `RecordTcaRequest` wire types mirroring the Analytics domain records
- `ui/workbench/src/App.tsx`: TCA tab added to the nav
- `ui/workbench/vite.config.ts`: `/api/analytics` proxied to the Analytics.Api on `:5001` (more specific than the `:5000` StrategyEngine proxy)
- `ui/workbench/src/styles.css`: `.summary` block styling
- PR #151 merged: `feat(workbench): TCA monitor tab wired to Analytics.Api (Phase 6.2)`

## ✅ Done — Phase 6.3 Pub/Sub → BigQuery streaming
- `infra/analytics-streaming.tf` (new): Pub/Sub topic `bex-trade-events` + managed streaming subscription + managed BigQuery destination into the `bex_analytics` dataset + dedicated `bex-analytics` service account with a topic-scoped `roles/pubsub.publisher` grant; outputs for `trade_events_topic` / `analytics_dataset`
- `src/OMS/OMS.Domain/TradeEvent.cs` (new): the Pub/Sub wire contract (JSON property names are the BigQuery ingest shape), with `TradeEvent.From(ExecutionReport)` mapping (price = avg→last, qty = cum→open, status/side as enum strings)
- `src/OMS/OMS.Domain/ITradeEventPublisher.cs` (new): GCP-free publish port; production swaps the double for the Pub/Sub publisher once item #13's workload-identity pipeline lands
- `src/OMS/OMS.Infrastructure/Publishers/InMemoryTradeEventPublisher.cs` (new): captures published events for callers + tests
- `src/OMS/OMS.Application/OrderService.cs`: optional `ITradeEventPublisher?` dependency (pre-6.3 constructor shape still compiles); emits a TradeEvent after each execution-report persist (submit / cancel / replace)
- `src/OMS/OMS.Infrastructure/DependencyInjection.cs`: registered `ITradeEventPublisher` → in-memory publisher
- `tests/BEX.Integration.Tests/AnalyticsStreamingTests.cs` (new): Terraform invariants against `infra/analytics-streaming.tf` + producer tests (OrderService emits per lifecycle transition; TradeEvent.From mapping)
- PR #152 merged: `feat(oms,infra): Pub/Sub → BigQuery streaming analytics backbone (Phase 6.3)`

## ✅ Done — Phase 6.4 Looker Studio TCA + strategy-performance dashboards
- `src/Analytics/Analytics.Domain/TcaEvent.cs` (new): TCA event Pub/Sub wire contract (`TcaEvent.From(TcaRecord)` carries slippage-bps / implementation-shortfall pre-computed so the BigQuery dashboards only aggregate)
- `src/Analytics/Analytics.Domain/ITcaEventPublisher.cs` (new): GCP-free TCA publish port, mirroring the OMS `ITradeEventPublisher`
- `src/Analytics/Analytics.Infrastructure/Publishers/InMemoryTcaEventPublisher.cs` (new): in-memory double; registered in `Analytics.Infrastructure/DependencyInjection.cs`
- `src/Analytics/Analytics.Application/TcaService.cs`: optional `ITcaEventPublisher?` dependency (the single-arg shape used by `TcaFlowTests` still compiles); streams a `TcaEvent` on every recorded fill
- `infra/looker-dashboards.tf` (new): `bex-tca-events` Pub/Sub topic + the topic-scoped `roles/pubsub.publisher` grant on the `bex-analytics` service account + a dataset-scoped `roles/bigquery.dataViewer` grant on `bex_analytics` so the Looker Studio connection can read the streamed events; `tca_events_topic` output. (The managed BigQuery streaming destination is created in the console, and the Looker Studio dashboards themselves are wired up against the committed SQL — the pinned Terraform provider exposes no Looker Studio / `google_bigquery_subscription` resources.)
- `dashboards/` (new): version-controlled dashboard query model — `README.md` (data path + wiring) and the BigQuery queries `tca_by_client.sql`, `tca_by_instrument.sql`, `tca_daily_trend.sql`, `strategy_performance_by_client.sql`, all reading `bex_analytics`
- `tests/BEX.Integration.Tests/TcaDashboardTests.cs` (new): producer tests (TcaService streams per fill; optional-publisher shape; `TcaEvent.From` mapping) + Terraform invariants against `infra/looker-dashboards.tf` + the `dashboards/` SQL/README assertions
- `dotnet build` clean (0 warnings / 0 errors); `dotnet test` 121/121 passing
- PR #153 merged: `feat(analytics,infra): TCA event streaming + Looker Studio dashboard query model (Phase 6.4)`

### Remaining for Phase 6
- [x] Looker Studio TCA + strategy-performance dashboards (read `bex_analytics`) — query model + data access committed (#153); point the Looker Studio dashboards at `dashboards/*.sql` (GCP console)
- [x] Live BigQuery/Pub/Sub streaming backbone (done in Phase 6.3 — topic/subscription/destination; GCP Pub/Sub SDK producer lands with item #13's workload-identity pipeline)
- [x] Workbench tab for TCA (done in Phase 6.2, #151)

---

## ✅ Done — Phase 7 Compliance / Surveillance

### BEX.Compliance bounded context
- `src/Compliance/Compliance.Domain/SurveillanceAlert.cs`: `SurveillanceAlert` record (alertId, orderId, clientId, instrumentId, ruleId, checkType, severity, reason, limitValue, actualValue, DetectedAtUtc, DetectedAt fallback, IsAcknowledged) + `SurveillanceSeverity` enum (Warning | Critical)
- `src/Compliance/Compliance.Domain/ISurveillanceRepository.cs`: `ISurveillanceRepository` interface
- `src/Compliance/Compliance.Application/ISurveillanceService.cs`: `RecordAlertAsync`, `GetAlertsByClientAsync`, `GetAlertsBySeverityAsync`, `GetAlertsByCheckTypeAsync`, `GetUnacknowledgedAlertsAsync`, `AcknowledgeAlertAsync`
- `src/Compliance/Compliance.Application/SurveillanceService.cs`: in-memory-backed service implementation
- `src/Compliance/Compliance.Infrastructure/InMemorySurveillanceRepository.cs`: in-memory repository double
- `src/Compliance/Compliance.Infrastructure/DependencyInjection.cs`: registered `ISurveillanceRepository` → `InMemorySurveillanceRepository`
- `src/Compliance/Compliance.Application/DependencyInjection.cs`: registered `ISurveillanceService` → `SurveillanceService`
- `src/Compliance/Compliance.Api/Program.cs`: minimal API host
- `src/Compliance/Compliance.Api/ComplianceEndpoints.cs`: `POST /api/compliance/alerts`, `GET /api/compliance/alerts/client/{clientId}`, `GET .../severity/{severity}`, `GET .../checktype/{checkType}`, `GET .../unacknowledged`, `POST .../{alertId}/acknowledge`

### Workbench Compliance tab
- `ui/workbench/src/components/Compliance.tsx`: unacknowledged-surveillance-alert table (time, severity, client, instrument, rule, check, reason, Ack action) + push form to record a new alert
- `ui/workbench/src/App.tsx`: `compliance` added to `Tab` type, nav button, tab rendering
- `ui/workbench/src/api.ts`: `recordAlert`, `getUnacknowledgedAlerts`, `getAlertsByClient`, `getAlertsBySeverity`, `getAlertsByCheckType`, `acknowledgeAlert`
- `ui/workbench/src/types.ts`: `SurveillanceAlert` / `RecordAlertRequest` wire types mirroring the Compliance domain records
- `ui/workbench/src/styles.css`: `.critical` row highlight

---
- `.vscode/settings.json` should NOT be committed — already gitignored/excluded
