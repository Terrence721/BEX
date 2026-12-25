import { useEffect, useState } from 'react';

interface RiskBreach {
  breachId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  checkType: string;
  severity: 'Warning' | 'Critical';
  reason: string;
  limitValue: number;
  actualValue: number;
  breachedAt: string;
  isAcknowledged: boolean;
}

export default function RiskBreaches() {
  const [breaches, setBreaches] = useState<RiskBreach[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [severity, setSeverity] = useState<'all' | 'Warning' | 'Critical'>('all');

  async function load() {
    setError(null);
    try {
      const res = await fetch('/api/risk/breaches/unacknowledged');
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = await res.json();
      setBreaches(data);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  useEffect(() => { load(); }, []);

  async function acknowledge(id: string) {
    try {
      const res = await fetch(`/api/risk/breaches/${id}/acknowledge`, { method: 'POST' });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      setBreaches((prev) => prev.filter((b) => b.breachId !== id));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  const filtered = severity === 'all' ? breaches : breaches.filter((b) => b.severity === severity);

  return (
    <section aria-label="Risk breaches">
      <h2>Risk breach monitor</h2>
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
            <th>Check</th>
            <th>Reason</th>
            <th>Action</th>
          </tr>
        </thead>
        <tbody>
          {filtered.map((b) => (
            <tr key={b.breachId} className={b.severity === 'Critical' ? 'critical' : undefined}>
              <td>{new Date(b.breachedAt).toLocaleTimeString()}</td>
              <td>{b.severity}</td>
              <td>{b.clientId}</td>
              <td>{b.instrumentId}</td>
              <td>{b.checkType}</td>
              <td>{b.reason}</td>
              <td><button onClick={() => acknowledge(b.breachId)}>Ack</button></td>
            </tr>
          ))}
          {filtered.length === 0 && (
            <tr><td colSpan={7}>No unacknowledged breaches.</td></tr>
          )}
        </tbody>
      </table>
    </section>
  );
}
