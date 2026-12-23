import { useEffect, useState } from 'react';
import {
  acknowledgeAlert,
  getUnacknowledgedAlerts,
  recordAlert,
} from '../api';
import type { RecordAlertRequest, SurveillanceAlert } from '../types';

// Compliance monitor (Phase 7): unacknowledged surveillance-alert table wired to the
// Compliance.Api /api/compliance/alerts endpoints, plus a push form to record a new
// alert. Mirrors the RiskBreaches load/filter/table shape.
export default function Compliance() {
  const [alerts, setAlerts] = useState<SurveillanceAlert[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [severity, setSeverity] = useState<'all' | 'Warning' | 'Critical'>('all');

  // push-form fields
  const [orderId, setOrderId] = useState('');
  const [clientId, setClientId] = useState('');
  const [instrumentId, setInstrumentId] = useState('');
  const [ruleId, setRuleId] = useState('');
  const [checkType, setCheckType] = useState('');
  const [reason, setReason] = useState('');
  const [limitValue, setLimitValue] = useState('');
  const [actualValue, setActualValue] = useState('');

  async function load() {
    setError(null);
    try {
      const data = await getUnacknowledgedAlerts();
      setAlerts(data);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  useEffect(() => { load(); }, []);

  async function push() {
    const limitNum = parseFloat(limitValue);
    const actualNum = parseFloat(actualValue);
    if ([limitNum, actualNum].some(Number.isNaN)) {
      setError('Limit and actual values must be numbers.');
      return;
    }
    try {
      const req: RecordAlertRequest = {
        orderId,
        clientId,
        instrumentId,
        ruleId,
        checkType,
        severity: 'Warning',
        reason,
        limitValue: limitNum,
        actualValue: actualNum,
      };
      await recordAlert(req);
      await load();
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  async function acknowledge(id: string) {
    try {
      await acknowledgeAlert(id);
      setAlerts((prev) => prev.filter((a) => a.alertId !== id));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  const filtered = severity === 'all' ? alerts : alerts.filter((a) => a.severity === severity);

  return (
    <section aria-label="Compliance surveillance">
      <h2>Compliance monitor</h2>
      <div className="controls">
        <label>
          Severity{' '}
          <select value={severity} onChange={(e) => setSeverity(e.target.value as typeof severity)}>
            <option value="all">All</option>
            <option value="Warning">Warning</option>
            <option value="Critical">Critical</option>
          </select>
        </label>
        <button onClick={load}>Refresh</button>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      <table>
        <thead>
          <tr>
            <th>Time</th>
            <th>Severity</th>
            <th>Client</th>
            <th>Instrument</th>
            <th>Rule</th>
            <th>Check</th>
            <th>Reason</th>
            <th>Action</th>
          </tr>
        </thead>
        <tbody>
          {filtered.map((a) => (
            <tr key={a.alertId} className={a.severity === 'Critical' ? 'critical' : undefined}>
              <td>{new Date(a.detectedAt).toLocaleTimeString()}</td>
              <td>{a.severity}</td>
              <td>{a.clientId}</td>
              <td>{a.instrumentId}</td>
              <td>{a.ruleId}</td>
              <td>{a.checkType}</td>
              <td>{a.reason}</td>
              <td><button onClick={() => acknowledge(a.alertId)}>Ack</button></td>
            </tr>
          ))}
          {filtered.length === 0 && (
            <tr><td colSpan={8}>No unacknowledged surveillance alerts.</td></tr>
          )}
        </tbody>
      </table>

      <h3>Record surveillance alert</h3>
      <div className="controls">
        <label>
          Order <input value={orderId} onChange={(e) => setOrderId(e.target.value)} />
        </label>
        <label>
          Client <input value={clientId} onChange={(e) => setClientId(e.target.value)} />
        </label>
        <label>
          Instrument{' '}
          <input value={instrumentId} onChange={(e) => setInstrumentId(e.target.value)} />
        </label>
        <label>
          Rule <input value={ruleId} onChange={(e) => setRuleId(e.target.value)} />
        </label>
        <label>
          Check type{' '}
          <input value={checkType} onChange={(e) => setCheckType(e.target.value)} />
        </label>
        <label>
          Reason <input value={reason} onChange={(e) => setReason(e.target.value)} />
        </label>
        <label>
          Limit <input value={limitValue} onChange={(e) => setLimitValue(e.target.value)} />
        </label>
        <label>
          Actual{' '}
          <input value={actualValue} onChange={(e) => setActualValue(e.target.value)} />
        </label>
        <button onClick={push}>Record alert</button>
      </div>
    </section>
  );
}
