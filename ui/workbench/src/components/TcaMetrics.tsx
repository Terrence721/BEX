import { useEffect, useState } from 'react';
import {
  getTcaByClient,
  getTcaSummaryByClient,
  recordTca,
} from '../api';
import type { TcaRecord, TcaSummary } from '../types';

// TCA monitor (Phase 6.2): per-client transaction-cost view backed by the
// Analytics.Api endpoints added in Phase 6.1 — records table plus a summary
// block (avg slippage bps, totals, window), with a push form to record a fill.
// Mirrors the RiskBreaches load/filter/table shape and the Blotter push form.
export default function TcaMetrics() {
  const [records, setRecords] = useState<TcaRecord[]>([]);
  const [summary, setSummary] = useState<TcaSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [clientId, setClientId] = useState('client-1');
  // cspell:ignore EURUSD
  const [instrument, setInstrument] = useState('EURUSD');
  const [arrival, setArrival] = useState('1.0800');
  const [exec, setExec] = useState('1.0804');
  const [quantity, setQuantity] = useState('1000');
  const [commission, setCommission] = useState('5');

  async function load() {
    setError(null);
    try {
      const [recs, sum] = await Promise.all([
        getTcaByClient(clientId),
        getTcaSummaryByClient(clientId),
      ]);
      setRecords(recs);
      setSummary(sum);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  useEffect(() => { load(); }, []);

  async function push() {
    const arrivalNum = parseFloat(arrival);
    const execNum = parseFloat(exec);
    const qtyNum = parseFloat(quantity);
    const commNum = parseFloat(commission);
    if ([arrivalNum, execNum, qtyNum, commNum].some(Number.isNaN)) {
      setError('Arrival, execution, quantity and commission must be numbers.');
      return;
    }
    try {
      const now = Date.now();
      await recordTca({
        tradeId: `tca-${now}`,
        orderId: `ord-${now}`,
        clientId,
        instrumentId: instrument,
        arrivalPrice: arrivalNum,
        executionPrice: execNum,
        quantity: qtyNum,
        commission: commNum,
      });
      await load();
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  const visible = instrument === '' ? records : records.filter((r) => r.instrumentId === instrument);

  return (
    <section aria-label="TCA monitor">
      <h2>TCA monitor</h2>
      <div className="controls">
        <label>
          Client <input value={clientId} onChange={(e) => setClientId(e.target.value)} />
        </label>
        <label>
          Instrument <input value={instrument} onChange={(e) => setInstrument(e.target.value)} />
        </label>
        <button onClick={load}>Refresh</button>
      </div>
      <div className="controls">
        <label>
          Arrival <input value={arrival} onChange={(e) => setArrival(e.target.value)} />
        </label>
        <label>
          Exec <input value={exec} onChange={(e) => setExec(e.target.value)} />
        </label>
        <label>
          Qty <input value={quantity} onChange={(e) => setQuantity(e.target.value)} />
        </label>
        <label>
          Commission <input value={commission} onChange={(e) => setCommission(e.target.value)} />
        </label>
        <button onClick={push}>Record fill</button>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      <table>
        <thead>
          <tr>
            <th>Time</th>
            <th>Trade</th>
            <th>Instrument</th>
            <th>Arrival</th>
            <th>Exec</th>
            <th>Slippage (bps)</th>
            <th>Shortfall</th>
            <th>Commission</th>
          </tr>
        </thead>
        <tbody>
          {visible.map((r) => (
            <tr key={r.tradeId}>
              <td>{new Date(r.executedAt).toLocaleTimeString()}</td>
              <td>{r.tradeId}</td>
              <td>{r.instrumentId}</td>
              <td>{r.arrivalPrice.toFixed(4)}</td>
              <td>{r.executionPrice.toFixed(4)}</td>
              <td>{r.slippageBps.toFixed(2)}</td>
              <td>{r.implementationShortfall.toFixed(2)}</td>
              <td>{r.commission.toFixed(2)}</td>
            </tr>
          ))}
          {visible.length === 0 && (
            <tr>
              <td colSpan={8}>No TCA records for this client{instrument ? ` and instrument ${instrument}` : ''}.</td>
            </tr>
          )}
        </tbody>
      </table>
      {summary && summary.tradeCount > 0 && (
        <section aria-label="TCA summary" className="summary">
          <h3>
            Summary — {summary.key} ({summary.tradeCount} trades)
          </h3>
          <p>
            Avg slippage <strong>{summary.averageSlippageBps.toFixed(2)} bps</strong> · total
            shortfall <strong>{summary.totalImplementationShortfall.toFixed(2)}</strong> · total
            commission <strong>{summary.totalCommission.toFixed(2)}</strong>
          </p>
        </section>
      )}
    </section>
  );
}
