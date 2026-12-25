# Looker Studio dashboards — TCA + strategy performance (Phase 6.4)

The TCA and strategy-performance dashboards for strategy owners and risk read
the `bex_analytics` BigQuery dataset. This directory holds the dashboards'
query model as version-controlled SQL; the dashboards themselves live in
Looker Studio (the pinned Terraform provider exposes no Looker Studio
connection/dashboard resources), wired up against these queries.

## Data path

```
Analytics service (GKE pod, bex-analytics SA)
  --publish--> bex-tca-events (Pub/Sub)
  bex-tca-events --managed streaming destination--> bex_analytics.bex_tca
OMS (GKE pod)
  --publish--> bex-trade-events (Pub/Sub)      (Phase 6.3)
  bex-trade-events --streaming--> bex_analytics.bex_trades
```

- `bex_analytics.bex_tca` — streamed `TcaEvent` JSON (see
  `src/Analytics/Analytics.Domain/TcaEvent.cs`). BigQuery maps the camelCase
  JSON property names to snake_case columns: `trade_id`, `order_id`,
  `client_id`, `instrument_id`, `arrival_price`, `execution_price`,
  `quantity`, `commission`, `slippage_bps`, `implementation_shortfall`,
  `at_utc`. The streaming destination is a managed BigQuery Pub/Sub
  destination (created in the BigQuery console, dataset `bex_analytics`,
  table `bex_tca`, JSON input, 30-day TTL — the same shape as the Phase 6.3
  trade destination; `infra/looker-dashboards.tf` carries the topic + grants).
- `bex_analytics.bex_trades` — streamed OMS `TradeEvent` JSON (Phase 6.3).

## Wiring the dashboards

1. Looker Studio → New → Connect → Google BigQuery (query editor), signing in
   as the `bex-analytics` service account or a user with
   `roles/bigquery.dataViewer` on `bex_analytics` (the dataset-scoped grant in
   `infra/looker-dashboards.tf`).
2. Create one query per `.sql` file below; each file is a complete,
   parameterizable query for one dashboard panel group.
3. Compose:
   - **TCA dashboard** — `tca_by_client.sql` (client cost table),
     `tca_by_instrument.sql` (instrument cost table),
     `tca_daily_trend.sql` (time series for the trend charts).
   - **Strategy-performance dashboard** —
     `strategy_performance_by_client.sql` (execution-quality + volume KPIs per
     client) with `tca_daily_trend.sql` for the time series.

All queries filter on `at_utc` so the dashboards can be scoped to a date
range in Looker Studio; same-day numbers because the events stream, not
batch.
