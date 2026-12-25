-- cSpell:ignore bigquery
-- Strategy-performance dashboard · execution quality + volume per client.
-- The strategy engines' execution quality is measured through the TCA events
-- (did the client pay more than the arrival price?) with traded quantity as
-- the activity weight; OMS trade events (bex_trades) carry the lifecycle
-- fill counts behind the volume figures.
SELECT
  tca.client_id,
  COUNT(*)                                             AS tca_trade_count,
  SUM(tca.quantity)                                    AS traded_quantity,
  ROUND(AVG(tca.slippage_bps), 2)                      AS average_slippage_bps,
  ROUND(SUM(tca.implementation_shortfall), 2)           AS total_implementation_shortfall,
  -- Execution cost as a fraction of arrival notional, in bps — the headline
  -- strategy-performance number (lower is better; 0 is at-the-arrival).
  CASE
    WHEN SUM(tca.arrival_price * tca.quantity) = 0 THEN 0
    ELSE ROUND(
      SUM(tca.implementation_shortfall) / SUM(tca.arrival_price * tca.quantity) * 10000,
      2)
  END                                                  AS shortfall_bps_of_notional,
  ROUND(SUM(tca.commission), 2)                        AS total_commission
FROM bex_analytics.bex_tca tca
GROUP BY tca.client_id
ORDER BY traded_quantity DESC;
