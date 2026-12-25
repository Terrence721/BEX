-- cSpell:ignore bigquery
-- TCA dashboard · cost per instrument.
-- Slippage bps relative to the arrival price; shortfall includes commission.
SELECT
  instrument_id,
  COUNT(*)                                             AS trade_count,
  ROUND(AVG(slippage_bps), 2)                          AS average_slippage_bps,
  ROUND(AVG(implementation_shortfall_bps), 2)          AS average_shortfall_bps,
  ROUND(SUM(implementation_shortfall), 2)               AS total_implementation_shortfall,
  ROUND(SUM(quantity), 2)                               AS total_quantity,
  MIN(at_utc) AS from_utc,
  MAX(at_utc) AS to_utc
FROM bex_analytics.bex_tca
GROUP BY instrument_id
ORDER BY total_implementation_shortfall DESC;
