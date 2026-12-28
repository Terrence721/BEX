<!-- cspell:ignore TWAP VWAP slnx cloudbuild -->

# 💱 BEX — FX Strategy Platform

A ground-up architecture and implementation of an FX trading platform serving broker-dealer and commercial-banking needs. The core bet: every FX trading behavior (market making, TWAP/VWAP execution, smart order routing, hedging, NDF pricing) is an interchangeable strategy implementation — split by capability (quoting, execution, market-data reactivity) rather than one wide interface — built on the GoF Strategy pattern and selected/versioned at runtime instead of hardcoded per client or desk. **That bet is now fully implemented**: eight .NET 11 bounded-context microservices (Strategy Engine, OMS, Risk, Pricing, Compliance, Settlement, Analytics, Reference Data), a React trading workbench, and ~600 hermetic tests, all architected for GCP/GKE with an Apigee-fronted partner surface.

## 🧭 Start Here

- **[Design Document](docs/fx-strategy-engine-design.md)** — business requirements, the strategy-pattern engine design, a 10-strategy catalog, GCP microservice architecture, CI/CD, security controls, and the phased rollout plan.
- **[`docs/diagrams/`](docs/diagrams/index.html)** — seven standalone diagrams going deeper than the design doc on each subsystem: strategy resolution, system architecture, order-placement sequence, data model, CI/CD, partner onboarding, deployment topology.
- **[`docs/adr/`](docs/adr/)** — architecture decision records (e.g. ADR 0001: multi-region active/active).
- **[`todo.md`](todo.md)** — the source of truth for phase-by-phase progress.
- **[Project board](https://github.com/users/Terrence721/projects/10)** — Backlog → Planned → In Progress → Verification & QA → Done, synced with `todo.md`.
- **[Milestones](https://github.com/Terrence721/BEX/milestones)** — one per rollout phase (MVP → Strategy breadth → Third-party GA → Scale).
- [Portfolio hub](https://terrence721.github.io/) · [GitHub profile](https://github.com/Terrence721) — this project in the context of this user's other work.

## 🧭 Why This Project Matters

The interesting design problem here isn't "build a trading system" — it's that a broker-dealer desk and a commercial bank's treasury desk need almost entirely different FX behaviors (market making and smart order routing vs. last-look cover-and-deal and corporate hedging programs) running on the *same* platform, for the *same* client base in some cases. Hardcoding that per-desk creates exactly the kind of branching logic nobody can safely change. The Strategy pattern turns that into a data problem instead of a code problem: which strategy a client gets is a `StrategyAssignment` row, resolved by capability-specific factories (`IQuotingStrategyFactory`/`IExecutionStrategyFactory`) and promoted through shadow → canary → live without a redeploy.

The same reasoning shows up in the infrastructure choices: one Cloud SQL instance per microservice with no cross-service joins, so a schema change in one service can't silently break another; a second CI/CD pipeline with an extra compliance gate specifically for anything that touches client-facing behavior or live trading logic, not for internal tooling; and branch protection on `main` that requires a PR for every change (even from the repo owner) but needs zero approvals, so the audit trail exists without blocking a solo maintainer.

## 🏗 Architecture Overview

Eight .NET 11 bounded contexts on GKE (GCP), behind two separate edges — an internal-only gateway and an Apigee-fronted partner surface (with Bronze/Silver/Gold tier rate limiting) — communicating through named Pub/Sub topics, with React covering the internal trading workbench and the partner-portal surface.

| Bounded context | Role |
|---|---|
| **StrategyEngine** | The heart: strategy catalog (market making, TWAP, SOR, VWAP, Iceberg, last-look, corporate hedging, netting, …), capability-split quoting/execution strategy factories, shadow → canary → live promotion, FIX wire adapter. |
| **OMS** | Clients, order lifecycle, execution reports, FIX connectivity. |
| **Risk** | Limits, Basel III capital math, breach monitor/acknowledge lifecycle (unacknowledged Critical breaches hold settlement via a cross-context gate). |
| **Pricing** | Quotes, spreads, and live FX base rates (ECB/Frankfurter source). |
| **Compliance** | Surveillance alerts that gate trading activity. |
| **Settlement** | Trade settlement transitions, held back by unacknowledged Critical risk breaches. |
| **Analytics** | TCA (trade cost analysis) events correlated against risk limits; Pub/Sub → BigQuery streaming; Looker Studio dashboards (`dashboards/`). |
| **ReferenceData** | Currencies, instruments, countries, holiday calendars, business-day logic. |

Each context is layered `.Domain` → `.Application` → `.Infrastructure` → `.Api` with its own Cloud SQL schema. `src/BEX.AppHost` is an Aspire host that orchestrates all eight services plus the dashboard locally. See [`docs/diagrams/system-architecture.html`](docs/diagrams/system-architecture.html) for the full edge-to-data breakdown, or the [design doc](docs/fx-strategy-engine-design.md#high-level-system-architecture) for the reasoning.

## 📋 Project Status

Phases 1–6 are complete (per `todo.md`, the source of truth):

- **Phase 1 — MVP.** ✅ Market making + TWAP strategies, internal React workbench, Cloud SQL schema/migrations, Terraform base, CI/CD pipeline, OMS/Risk/Pricing services.
- **Phase 2 — Strategy breadth.** ✅ SOR, hedging, netting strategies; DR region; partner portal in sandbox.
- **Phase 3 — Third-party GA.** ✅ Apigee production tier, FIX connectivity, full strategy catalog, canary strategy promotion.
- **Phase 4 — Scale.** ✅ Multi-region active/active evaluation, corporate hedging programs, expanded partner tiering.
- **Phase 5 — Risk & pricing completeness.** ✅ Client onboarding, Basel III capital, breach lifecycle, Apigee partner-tier reconciliation.
- **Phase 6 — TCA / analytics.** ✅ `Analytics` bounded context, workbench TCA tab, Pub/Sub → BigQuery streaming, Looker Studio dashboards.

Detail and history: [`todo.md`](todo.md) · [project board](https://github.com/users/Terrence721/projects/10).

## Repository Layout

```text
src/                 .NET 11 services — one folder per bounded context:
                     .Domain, .Application, .Infrastructure, .Api per context,
                     plus BEX.AppHost (Aspire host) and BEX.ServiceDefaults
web/BEX.Web/         The trading workbench — Vite + React 19 + TanStack Query,
                     live data from all eight services, offline banner, TCA tab
ui/                  Deployable UI builds (nginx + Docker): partner-portal and workbench
tests/               18 xUnit v3 test projects (Microsoft Testing Platform runner),
                     ~518 C# tests: per-context Domain + Application suites,
                     BEX.Infrastructure.Tests, and BEX.Integration.Tests
infra/               Terraform — GKE, Cloud SQL (per-service), network, DR replica,
                     active-active, analytics Pub/Sub→BigQuery streaming, Looker
apigee/              Apigee partner proxy config with tier-based rate limiting
k8s/                 Kustomize base + per-environment overlays
db/                  Schema migrations and seed data
dashboards/          Looker Studio TCA + strategy-performance SQL
docs/                Design doc, ADRs, standalone HTML diagrams
cloudbuild*.yaml     GCP Cloud Build pipelines (dev / uat / prod)
BEX.slnx             Solution file (XML-format .slnx, not classic .sln)
global.json          Pins the Microsoft.Testing.Platform test runner
todo.md              Phase-by-phase progress log — the source of truth
.devcontainer/       Isolated VS Code dev environment with scoped extensions
.github/             Dependabot config + Build CI workflow
```

## 🖥 Getting Started

Prerequisites: .NET 11 SDK (the solution targets `net11.0`; `global.json` pins the MTP test runner), Node 20+. Alternatively open [`BEX.code-workspace`](BEX.code-workspace) in VS Code and use **Dev Containers: Reopen in Container** for a fully scoped environment.

```powershell
# 1. Build everything
dotnet build BEX.slnx

# 2. Run the C# test suite (MTP runner; ~518 tests across 18 projects)
dotnet test

# 3. Start the Aspire stack (all eight .Api services + dashboard)
dotnet run --project src/BEX.AppHost
# → Aspire dashboard at https://localhost:17168,
#   services on :5015–:5093 (one port per context)
```

```bash
# 4. Start the workbench against the live backend
cd web/BEX.Web
npm install
npm run dev        # Vite on :5173, /api/* proxied to the eight services
npm test            # vitest + React Testing Library (~119 tests)
```

The workbench speaks to all eight services through its proxy and shows a "Backend reconnecting" banner when the Aspire stack is down or restarting.

---

On AI-assisted development: this project uses Claude Code for AI-assisted implementation — every change is directed, reviewed, and merged by Terrence Daniels.
