-- cSpell:ignore bigquery
-- TCA dashboard · daily trend (time series for the trend charts).
-- One row per calendar day (UTC): how execution cost has been moving.
SELECT
  DATE(at_utc)                                        AS day_utc,
  COUNT(*)                                             AS trade_count,
  ROUND(AVG(slippage_bps), 2)                          AS average_slippage_bps,
  ROUND(SUM(implementation_shortfall), 2)               AS total_implementation_shortfall,
  ROUND(SUM(commission), 2)                             AS total_commission
FROM bex_analytics.bex_tca
GROUP BY DATE(at_utc)
ORDER BY day_utc;
