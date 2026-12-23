-- cSpell:ignore bigquery
-- TCA dashboard · cost per client.
-- Reads the streamed TcaEvent table; slippage/shortfall arrive pre-computed,
-- so this is pure GROUP BY / AVG / SUM.
SELECT
  client_id,
  COUNT(*)                                             AS trade_count,
  ROUND(AVG(slippage_bps), 2)                          AS average_slippage_bps,
  ROUND(SUM(implementation_shortfall), 2)               AS total_implementation_shortfall,
  ROUND(SUM(commission), 2)                             AS total_commission,
  MIN(at_utc) AS from_utc,
  MAX(at_utc) AS to_utc
FROM bex_analytics.bex_tca
GROUP BY client_id
ORDER BY total_implementation_shortfall DESC;
