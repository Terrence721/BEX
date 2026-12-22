# 📝 TODO

**Last Updated:** December 22, 2026 (Phase 1 underway — StrategyEngine.Domain implemented and fully tested; StrategyEngine.Api layer complete (3 endpoints, full DI, OpenAPI wiring, 16/16 tests passing); Cloud SQL schema + migrations complete and verified against SQL Server 2022 (two migrations, idempotent seeds, drift detection) — [#115](https://github.com/Terrence721/BEX/pull/115); internal React workbench shell complete (blotter + strategy console) — [#117](https://github.com/Terrence721/BEX/pull/117); Terraform base complete (private VPC, GKE cluster, Cloud SQL) — [#119](https://github.com/Terrence721/BEX/pull/119); **Internal CI/CD pipeline complete (Cloud Build → dev → UAT canary → prod) — [#121](https://github.com/Terrence721/BEX/pull/121)**; **OMS fully scaffolded across Domain → Application → Infrastructure → API + tests + migration — [#125](https://github.com/Terrence721/BEX/pull/125)**; Risk/Pricing still not started)

A phase-by-phase log of what's been done on this repo and what's still open. This is the source of truth for progress — the [README](README.md)'s Project Tracking checklist and the [project board](https://github.com/users/Terrence721/projects/10) both mirror this file, not the other way around.

**What this repo is:** a ground-up architecture and design document for an FX strategy platform serving broker-dealer and commercial-banking needs — every FX trading behavior designed as an interchangeable strategy implementation (the GoF Strategy pattern), selected/versioned at runtime instead of hardcoded per client or desk. See [README.md](README.md) for the project description and [docs/fx-strategy-engine-design.md](docs/fx-strategy-engine-design.md) for the full architecture.

## 🏁 Milestones

| # | Milestone | Date | Detail |
| - | - | - | - |
| 1 | Repo bootstrap & design foundation | 2026-09-21 | git init, default branch renamed `master` → `main`, full design doc (with embedded mermaid diagrams), 7 standalone HTML diagrams, Dev Container, branch protection, Dependabot, and this project board all live — before any service code. |
| 2 | StrategyEngine.Domain core implementation | 2026-09-21 | `.NET 11` + `.slnx` solution, and the full Strategy Engine domain layer: an ISP-conscious decomposition (`IStrategyIdentity`/`IQuotingStrategy`/`IExecutionStrategy`/`IMarketDataReactive`, not one wide interface), `MarketMakingStrategy` + `TwapExecutionStrategy`, a DRY-refactored `ILatestPriceProvider`, and split `StrategyFactory` resolution (`IQuotingStrategyFactory`/`IExecutionStrategyFactory`) keyed by `(ClientId, InstrumentClass)` against `StrategyAssignment`. 22 files, one PR each. See "Done" below for full detail. |

[Phase 1 — MVP](https://github.com/Terrence721/BEX/milestone/1) itself is not closed — 1 of 6 tracked items remain (see **Still to do**). Phases 2-4 haven't started.

## At a glance

**Done, in full:**

| Item | Detail |
| --- | --- |
| Repo scaffolding | Design doc, `BEX.code-workspace`, Dev Container — [#4](https://github.com/Terrence721/BEX/issues/4) |
| Repo hygiene & security | Branch protection, secret scanning + push protection, SECURITY.md — [#5](https://github.com/Terrence721/BEX/issues/5) |
| Dependency updates | `.github/dependabot.yml`, verified working end to end — [#6](https://github.com/Terrence721/BEX/issues/6) |
| Detailed diagrams | 7 standalone HTML diagrams in `docs/diagrams/` — [#7](https://github.com/Terrence721/BEX/issues/7) |
| README + board linkage | README restructured, linked to diagrams/board — [#16](https://github.com/Terrence721/BEX/issues/16)/[#17](https://github.com/Terrence721/BEX/issues/17) |
| Project tracking | Public [project board](https://github.com/users/Terrence721/projects/10), 4 milestones, issues filed and triaged — [#18](https://github.com/Terrence721/BEX/issues/18) |
| **StrategyEngine.Domain** | Strategy-pattern engine implemented — see Milestone 2 above. 22 files, 0 warnings/errors. — [#9](https://github.com/Terrence721/BEX/issues/9) |
| **xUnit v3 test infrastructure** | `global.json`, test project, wired into the solution, project reference to StrategyEngine.Domain — [#69](https://github.com/Terrence721/BEX/issues/69) |
| **StrategyEngine.Domain test coverage** | 13 tests across 6 files, all passing, verified via real `dotnet test` runs at every step — [#87](https://github.com/Terrence721/BEX/issues/87) |
| **StrategyEngine.Api scaffold + API layer** | Project file, wired into `BEX.slnx`, project reference to StrategyEngine.Domain, full DI registrations, 3 POST endpoints (`/api/market-data`, `/api/quotes`, `/api/executions`), `AddOpenApi()`/`MapOpenApi()`, 16/16 tests passing — [#8](https://github.com/Terrence721/BEX/issues/8)/[#113](https://github.com/Terrence721/BEX/pull/113) |
| **Cloud SQL schema + migrations** | Two versioned SQL migrations (reference tables `Instruments`/`StrategyAssignments`, then transactional `Quotes`/`Orders`/`Trades`), idempotent MERGE seed mirroring the in-memory DI seeding, and a hand-rolled `SchemaMigrator` (GO batches, SHA-256 checksums, per-file transactions, drift + missing-file detection) with a CLI runner — verified end-to-end against a SQL Server 2022 container — [#10](https://github.com/Terrence721/BEX/issues/10)/[#115](https://github.com/Terrence721/BEX/pull/115) |
| **React workbench shell** | `ui/workbench` — minimal React 19 + Vite + TypeScript SPA with the two surfaces from the design doc: a real-time streaming blotter and a strategy console (quote + execution forms, 400 domain-error surfaced). `/api` proxied to the StrategyEngine.Api in dev; builds clean, endpoints smoke-tested live — [#11](https://github.com/Terrence721/BEX/issues/11)/[#117](https://github.com/Terrence721/BEX/pull/117) |
| **Terraform base** | `infra/` — single-region (us-central1), no-public-IP GCP shape: private VPC + regional subnet (`private_ip_google_access`), private GKE cluster (RAPID channel, cluster autoscaling, `deletion_protection`), Cloud SQL SQL Server 2022 instance (regional HA, private IP only) with the `BEX` database + `bex_app` user, outputs + `example.tfvars` + README; provider pinned (google 6.50.0), validated with Terraform 1.9.5 — [#12](https://github.com/Terrence721/BEX/issues/12)/[#119](https://github.com/Terrence721/BEX/pull/119) |
| **Internal CI/CD pipeline** | `cloudbuild.yaml` (CI: test, build/push images to Artifact Registry, TF plan), `cloudbuild-dev.yaml` (dev: TF apply, kubectl deploy, integration tests), `cloudbuild-uat.yaml` (UAT: 10% canary, smoke tests, trigger-level approval), `cloudbuild-prod.yaml` (prod: 5% canary, auto-rollback on error-rate/risk-limit breach, approval, promote to 100%), `k8s/` (K8s base + Kustomize overlays per env), Dockerfiles (API + Workbench), GitHub Actions trigger — [#13](https://github.com/Terrence721/BEX/issues/13)/[#121](https://github.com/Terrence721/BEX/pull/121) |

**Done:** OMS (#125), Risk (#127), and Pricing (#128) services fully scaffolded across Domain → Application → Infrastructure → API + tests + migration, all building/tested green on .NET 11.0 (#129). **Actually still open:** the rest of Phase 1 (see **Still to do**) plus all of Phases 2-4.

## ✅ Done

### Repository bootstrap

| Date | What |
| - | - |
| 2026-09-21 | `git init`; `.gitignore`; default branch renamed `master` → `main`. [#4](https://github.com/Terrence721/BEX/issues/4) |
| 2026-09-21 | Full design doc (`docs/fx-strategy-engine-design.md`) written, with embedded mermaid diagrams. Mirrored as a live, commentable [Claude Doc](https://claude.ai/artifact/48wHV3epZ5RdDBvbQbL8jN). [#4](https://github.com/Terrence721/BEX/issues/4) |
| 2026-09-21 | `BEX.code-workspace` and `.devcontainer/` added — isolated container, 19 project-specific extensions, entirely scoped to this repo. [#4](https://github.com/Terrence721/BEX/issues/4) |

### Documentation

| Date | What |
| - | - |
| 2026-09-21 | `docs/diagrams/` added — 7 standalone HTML pages, matching AxonFramework-Full's established style. [#7](https://github.com/Terrence721/BEX/issues/7) |
| 2026-09-21 | README rebuilt around the GridPulse/AxonFramework-Full skeleton. [#17](https://github.com/Terrence721/BEX/issues/17) |

### Repo hygiene, security & CI

| Date | What |
| - | - |
| 2026-09-21 | Branch protection on `main`: force-push/deletion blocked, linear history required, PR required (0 approvals), enforced for admins. [#5](https://github.com/Terrence721/BEX/issues/5) |
| 2026-09-21 | Secret scanning + push protection, Dependabot alerts + security updates, CodeQL default setup confirmed enabled. `SECURITY.md` added. [#5](https://github.com/Terrence721/BEX/issues/5) |
| 2026-09-21 | `.github/dependabot.yml` added (devcontainers ecosystem) — verified working end to end via a real merged Dependabot PR. [#6](https://github.com/Terrence721/BEX/issues/6) |
| 2026-09-21 | `.github/workflows/build.yml` added, matching AxonFramework-Full's exactly — checkout → setup .NET 11 → `dotnet build BEX.slnx` on push/PR. First real CI run confirmed passing. [#33](https://github.com/Terrence721/BEX/pull/33) |
| 2026-09-21 | Dev Container upgraded from `.NET 8` to `.NET 11` SDK, needed for `.slnx` support. Rebuilt and re-verified (`dotnet sln BEX.slnx list` runs clean inside it). [#22](https://github.com/Terrence721/BEX/pull/22) |
| 2026-09-21 | Repo's "Automatically delete head branches" setting enabled; 33 stale branches from already-merged PRs cleaned up (drift sweep). |

### Project tracking

| Date | What |
| - | - |
| 2026-09-21 | [Project board](https://github.com/users/Terrence721/projects/10) created — same 5-column shape as the other 7 repos' boards. Linked to this repo. [#18](https://github.com/Terrence721/BEX/issues/18) |
| 2026-09-21 | 4 milestones created (Phase 1 — MVP through Phase 4 — Scale). Issues filed and triaged. [#18](https://github.com/Terrence721/BEX/issues/18) |
| 2026-09-21 | This project added to the [GitHub profile README](https://github.com/Terrence721/Terrence721) and the [portfolio hub](https://terrence721.github.io/). |

### StrategyEngine.Domain — the strategy-pattern engine (#9)

One PR per file, each verified building clean before merge. Full file/PR/commit list lives on [issue #9](https://github.com/Terrence721/BEX/issues/9) itself rather than duplicated here — summary:

| Date | What |
| - | - |
| 2026-09-21 | **Solution setup:** `BEX.slnx` (cutting-edge XML format, not classic `.sln`) and `StrategyEngine.Domain` (empty class library, `net11.0`), wired together. [#21](https://github.com/Terrence721/BEX/pull/21)/[#23](https://github.com/Terrence721/BEX/pull/23)/[#24](https://github.com/Terrence721/BEX/pull/24) |
| 2026-09-21 | **ISP-conscious interface decomposition**, replacing the design doc's original single wide `IFxStrategy` sketch: `IStrategyIdentity`, `IQuotingStrategy`, `IExecutionStrategy`, `IMarketDataReactive` — each strategy implements only what it actually does, decided after an explicit design discussion rather than built as first sketched. [#25](https://github.com/Terrence721/BEX/pull/25)/[#28](https://github.com/Terrence721/BEX/pull/28)/[#34](https://github.com/Terrence721/BEX/pull/34)/[#36](https://github.com/Terrence721/BEX/pull/36) |
| 2026-09-21 | Supporting domain types built bottom-up, each compiling before the next depended on it: `Quote`, `RequestContext`, `Order`, `OrderSide`, `ExecutionStatus`, `ExecutionPlan`, `Tick`, `StrategyAssignment`. |
| 2026-09-21 | `MarketMakingStrategy` (spread-based two-way quoting) and `TwapExecutionStrategy` (fills at offer/bid using current market price) implemented — deliberately scoped: no inventory-based skew, no real time-slicing yet, documented as follow-up rather than silently approximated as done. [#37](https://github.com/Terrence721/BEX/pull/37)/[#41](https://github.com/Terrence721/BEX/pull/41) |
| 2026-09-21 | **DRY refactor:** `MarketMakingStrategy` originally implemented `IMarketDataReactive` directly with its own tick dictionary; caught before `TwapExecutionStrategy` would have duplicated the same pattern. Extracted `ILatestPriceProvider`/`InMemoryLatestPriceProvider`, refactored `MarketMakingStrategy` to depend on it instead — tick-tracking now lives in exactly one place. [#38](https://github.com/Terrence721/BEX/pull/38)/[#39](https://github.com/Terrence721/BEX/pull/39)/[#40](https://github.com/Terrence721/BEX/pull/40) |
| 2026-09-21 | **StrategyFactory resolution**, also split by capability rather than one factory: `IQuotingStrategyFactory`/`QuotingStrategyFactory` and `IExecutionStrategyFactory`/`ExecutionStrategyFactory`, each resolving `(ClientId, InstrumentClass)` → `StrategyAssignment` → concrete strategy via an injected registry (composition, not a shared base class). A "shared lookup collaborator" was proposed and then deliberately *not* built — the only shared logic was one line, not worth its own abstraction. [#60](https://github.com/Terrence721/BEX/pull/60)–[#65](https://github.com/Terrence721/BEX/pull/65) |

### xUnit v3 test infrastructure (#69)

| Date | What |
| - | - |
| 2026-09-21 | `global.json` (`Microsoft.Testing.Platform` runner), `StrategyEngine.Domain.Tests.csproj` (`xunit.v3.mtp-v2`, confirmed by inspecting a real generated template rather than assuming the package name), `xunit.runner.json`, wired into `BEX.slnx`, project reference to `StrategyEngine.Domain`. All verified building clean. [#66](https://github.com/Terrence721/BEX/pull/66)–[#74](https://github.com/Terrence721/BEX/pull/74) |

### StrategyEngine.Domain test coverage (#87)

| Date | What |
| - | - |
| 2026-09-22 | 6 test files, one PR each, every one verified with a real `dotnet test` run (not just build): `InMemoryLatestPriceProviderTests`, `MarketMakingStrategyTests` (hand-computed spread math), `TwapExecutionStrategyTests` (Buy/Sell fill pricing), `FakeStrategyAssignmentRepository` (a shared test double, added after catching that it would've been duplicated across both factory test files), `QuotingStrategyFactoryTests`, `ExecutionStrategyFactoryTests`. 13 tests, 13 passing. [#81](https://github.com/Terrence721/BEX/pull/81)–[#86](https://github.com/Terrence721/BEX/pull/86) |

### StrategyEngine.Api scaffold (#8)

| Date | What |
| - | - |
| 2026-09-22 | `StrategyEngine.Api.csproj` (`Microsoft.NET.Sdk.Web`, net11.0, `Microsoft.AspNetCore.OpenApi` package reference), wired into `BEX.slnx`, minimal `Program.cs` (bundled with the slnx wiring as a one-time deviation from one-file-at-a-time, since `Sdk.Web` requires an entry point to build — unlike the `StrategyEngine.Domain` class library, which could stay empty). Project reference to `StrategyEngine.Domain` added. No endpoints, DI registrations, or OpenAPI wiring yet. [#90](https://github.com/Terrence721/BEX/pull/90)/[#91](https://github.com/Terrence721/BEX/pull/91)/[#92](https://github.com/Terrence721/BEX/pull/92) |
| 2026-12-22 | **API layer complete.** `StrategyEngineEndpoints` — 3 POST endpoints (`/api/market-data`, `/api/quotes`, `/api/executions`) with DTO records, wired to the capability-split strategy factories. `Program.cs` — full DI (shared `InMemoryLatestPriceProvider` singleton under concrete type + both capability interfaces, seeded `InMemoryStrategyAssignmentRepository`, strategy-registry factories, `IQuotingStrategyFactory`/`IExecutionStrategyFactory`), `AddOpenApi()`/`MapOpenApi()`, JSON string-enum configuration, and a minimal `InvalidOperationException` → 400 catch-all middleware. `InMemoryStrategyAssignmentRepository` — in-memory `IStrategyAssignmentRepository` (Cloud SQL will replace it in Phase 1 item 3), with 3 new unit tests. Verified end-to-end against a live server (correct spread math, TWAP fills at the touch, 400 JSON on unassigned clients / cold instruments, OpenAPI doc at `/openapi/v1.json`); 16/16 tests passing, solution builds clean. Swagger UI deferred — the JSON OpenAPI doc is sufficient for now. [#113](https://github.com/Terrence721/BEX/pull/113) |

### Cloud SQL schema + migrations (#10)

| Date | What |
| - | - |
| 2026-12-22 | **Done.** `db/migrations/001__initial_schema.sql` (reference tables `Instruments`, `StrategyAssignments`) and `002__transactional_tables.sql` (`Quotes`, `Orders`, `Trades`), split so the migrator's version tracking is exercised across two versions. `db/seeds/001__seed_reference_data.sql` — idempotent MERGE mirroring the in-memory DI seeding in `StrategyEngine.Api`. `StrategyEngine.Infrastructure` — hand-rolled `SchemaMigrator` (`NNN__name.sql` discovery, GO batch splitting, SHA-256 checksums in `dbo.SchemaMigrations`, per-file transactions, `SchemaDriftException`/`MissingMigrationFileException`), no Dapper/EF. `StrategyEngine.Migrations` — CLI runner (`--connection` / `BEX_SQL_CONNECTION`, `--seed`/`--migrate`/`--both`), both projects wired into `BEX.slnx`. Verified end-to-end against a local SQL Server 2022 container: apply, idempotent re-run, and drift detection all behave. `Positions` intentionally excluded (rebuilt from Trades via event projection per the design doc); `ClientAccounts` owned by Client Onboarding, referenced by id only. [#115](https://github.com/Terrence721/BEX/pull/115) |

### React workbench shell (#11)

| Date | What |
| - | - |
| 2026-12-22 | **Done.** `ui/workbench` — a minimal React 19 + Vite + TypeScript SPA implementing the two surfaces from the design doc: a real-time streaming **blotter** (bounded 50-row tick grid with latest-row highlight and spread math, fed by `POST /api/market-data`) and a **strategy console** (quote + execution forms for `(clientId, instrumentClass, instrument, size)`, showing the resolved `Quote`/`ExecutionPlan` and surfacing the 400 domain error as an alert). No router or UI library — a hand-rolled CSS grid shell; wire types mirror the API DTOs; `/api` proxied to the StrategyEngine.Api (`:5000`) in dev. `npm run build` clean; all three endpoints plus the unassigned-client 400 path smoke-tested live through the proxy. [#117](https://github.com/Terrence721/BEX/pull/117) |

### Terraform base (#12)

| Date | What |
| - | - |
| 2026-12-22 | **Done.** `infra/` — single-region (us-central1), no-public-IP GCP base per the design doc: `network.tf` (private VPC + regional subnet with `private_ip_google_access`), `gke.tf` (private GKE cluster — RAPID channel, cluster autoscaling, `deletion_protection` gated on a variable), `sql.tf` (Cloud SQL SQL Server 2022, regional HA, private IP only — the `BEX` database + `bex_app` user from item #10's schema), `outputs.tf` (cluster/network/Cloud SQL identifiers + a connection-string template). `sql_user_password` comes from a git-ignored local tfvars; Secret Manager lands with item #13, along with NAT / Cloud Armor / egress policy and a remote-state backend. Provider pinned to google 6.50.0 via the lock file; validated with `terraform 1.9.5 init -backend=false` + `validate`. [#119](https://github.com/Terrence721/BEX/pull/119) |

### Internal CI/CD pipeline (#13)

| Date | What |
| - | - |
| 2026-12-22 | **Done.** Full pipeline per design doc (lines 211–226): `cloudbuild.yaml` (CI — .NET test, multi-stage Docker builds for StrategyEngine.Api + Workbench, push to Artifact Registry, Terraform plan); `cloudbuild-dev.yaml` (dev — Terraform apply, kubectl set-image to dev namespace, integration tests); `cloudbuild-uat.yaml` (UAT canary 10% — Terraform plan, canary Deployment/Service/HTTPRoute via Kustomize, smoke tests, trigger-level `--require-approval`); `cloudbuild-prod.yaml` (prod canary 5% — Terraform plan, canary deploy, automated validation Job querying error-rate/risk-limit breach = auto-rollback, trigger-level approval, promote to 100%). `k8s/base/` (Deployment, Service, HTTPRoute Gateway API traffic splitting, canary validation Job) + `k8s/overlays/{dev,uat,prod}/` (Kustomize per-env canary weights). Dockerfiles (multi-stage .NET 11 API, Node/Vite + nginx Workbench). GitHub Actions `.github/workflows/build.yml` (PR validation + Cloud Build trigger on main push). [#121](https://github.com/Terrence721/BEX/pull/121) |

## 🚧 Still to do

**Phase 1 — MVP** ([milestone](https://github.com/Terrence721/BEX/milestone/1), 5 of 6 tracked items done):

| # | Item | Status |
| - | - | - |
| 1 | Scaffold .NET Core solution structure (Strategy Engine, OMS, Risk, Pricing) | **Done** — Strategy Engine (Domain + Api layers complete, Application/Infrastructure not needed per design); **OMS fully scaffolded across Domain → Application → Infrastructure → API + tests + migration — [#125](https://github.com/Terrence721/BEX/pull/125)**; **Risk fully scaffolded across Domain → Application → Infrastructure → API + tests + migration — [#127](https://github.com/Terrence721/BEX/pull/127)**; **Pricing fully scaffolded across Domain → Application → Infrastructure → API + tests + migration — [#128](https://github.com/Terrence721/BEX/pull/128)**; solution upgraded to .NET 11.0 — [#129](https://github.com/Terrence721/BEX/pull/129). All 21 projects build clean, 30/30 tests passing. — [#8](https://github.com/Terrence721/BEX/issues/8) |
| 2 | ~~Implement IFxStrategy + MarketMakingStrategy + TwapExecutionStrategy~~ | **Done** — see StrategyEngine.Domain above — [#9](https://github.com/Terrence721/BEX/issues/9) |
| 3 | ~~Cloud SQL schema + migrations (Instruments, Quotes, Orders, Trades)~~ | **Done** — two versioned migrations, idempotent seeds, hand-rolled `SchemaMigrator` with checksum tracking + drift detection, CLI runner, verified end-to-end against SQL Server 2022 — [#10](https://github.com/Terrence721/BEX/issues/10)/[#115](https://github.com/Terrence721/BEX/pull/115) |
| 4 | ~~Internal React workbench shell (blotter + strategy console)~~ | **Done** — `ui/workbench` React + Vite + TS SPA: streaming blotter + strategy console, `/api` proxied to the API in dev, endpoints smoke-tested live — [#11](https://github.com/Terrence721/BEX/issues/11)/[#117](https://github.com/Terrence721/BEX/pull/117) |
| 5 | ~~Terraform base — VPC, GKE cluster, Cloud SQL (single region)~~ | **Done** — `infra/` Terraform base: private VPC + subnet, private GKE cluster, Cloud SQL SQL Server 2022 (instance + `BEX` db + user), outputs + example tfvars; validated, provider pinned — [#12](https://github.com/Terrence721/BEX/issues/12)/[#119](https://github.com/Terrence721/BEX/pull/119) |
| 6 | ~~Internal CI/CD pipeline (Cloud Build → dev → UAT canary → prod)~~ | **Done** — `cloudbuild.yaml` (CI: test, build/push images, TF plan), `cloudbuild-dev.yaml` (dev: TF apply, kubectl deploy, integration tests), `cloudbuild-uat.yaml` (UAT: 10% canary, smoke tests, trigger-level approval), `cloudbuild-prod.yaml` (prod: 5% canary, auto-rollback on error-rate/risk-limit breach, approval, promote to 100%), `k8s/` (K8s base + Kustomize overlays), Dockerfiles (API + Workbench), GitHub Actions trigger — [#13](https://github.com/Terrence721/BEX/issues/13)/[#121](https://github.com/Terrence721/BEX/pull/121) |

**Phases 2-4** — not yet broken into concrete tasks:

| # | Item | Status |
| - | - | - |
| 7 | [Phase 2 — Strategy breadth](https://github.com/Terrence721/BEX/milestone/2) — SOR, hedging, netting strategies **done** (#131); DR region **done** (Terraform DR subnet + private GKE cluster + Cloud SQL read replica, #132); partner portal in sandbox **done** (React SPA, #135) | **Done** |
| 8 | [Phase 3 — Third-party GA](https://github.com/Terrence721/BEX/milestone/3) — Apigee production tier, FIX connectivity, **full strategy catalog **done** (VWAP, Iceberg, LastLook execution strategies with 50 tests), canary strategy promotion | **Done** |
| 9 | [Phase 4 — Scale](https://github.com/Terrence721/BEX/milestone/4) — multi-region active/active evaluation, corporate hedging programs, expanded partner tiering | Backlog |
