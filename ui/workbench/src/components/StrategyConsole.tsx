import { useState } from 'react';
import { requestExecution, requestQuote } from '../api';
import type { ExecutionPlan, OrderSide, Quote } from '../types';

// Strategy console: request a two-way quote and run an execution for a
// (client, instrument class) pair, showing what the capability-split
// factories resolved. The seeded assignments are client-1/Spot -> market
// making and client-1/Futures -> TWAP; anything else 400s, which is the
// point — the console surfaces the domain's own message.
export default function StrategyConsole() {
  const [clientId, setClientId] = useState('client-1');
  const [instrumentClass, setInstrumentClass] = useState('Spot');
  const [instrumentId, setInstrumentId] = useState('EURUSD');
  const [size, setSize] = useState('100000');

  const [quote, setQuote] = useState<Quote | null>(null);
  const [plan, setPlan] = useState<ExecutionPlan | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const side: OrderSide = 'Buy';
  const orderId = `ord-${Date.now().toString(36)}`;

  async function runQuote() {
    run(() =>
      requestQuote({
        clientId,
        instrumentClass,
        instrumentId,
        requestedSize: parseFloat(size),
      }),
    );
  }

  async function runExecution() {
    run(() =>
      requestExecution({
        clientId,
        instrumentClass,
        order: { orderId, instrumentId, side, qty: parseFloat(size) },
      }),
    );
  }

  // Each button shows its own result; the shared error line carries the
  // API's 400 message (unassigned client, cold instrument).
  async function run(action: () => Promise<Quote | ExecutionPlan>) {
    setBusy(true);
    setError(null);
    try {
      const result = await action();
      if ('status' in result) setPlan(result as ExecutionPlan);
      else setQuote(result as Quote);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section aria-label="Strategy console">
      <h2>Strategy console</h2>
      <div className="controls">
        <label>
          Client <input value={clientId} onChange={(e) => setClientId(e.target.value)} />
        </label>
        <label>
          Instrument class{' '}
          <input value={instrumentClass} onChange={(e) => setInstrumentClass(e.target.value)} />
        </label>
        <label>
          Instrument <input value={instrumentId} onChange={(e) => setInstrumentId(e.target.value)} />
        </label>
        <label>
          Size <input value={size} onChange={(e) => setSize(e.target.value)} />
        </label>
        <button onClick={runQuote} disabled={busy}>
          Get quote
        </button>
        <button onClick={runExecution} disabled={busy}>
          Execute order
        </button>
      </div>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {quote && (
        <div>
          <h3>Quote</h3>
          <p>
            {quote.instrumentId} bid {quote.bid.toFixed(4)} / offer {quote.offer.toFixed(4)} at{' '}
            {new Date(quote.timestamp).toLocaleString()}
          </p>
        </div>
      )}
      {plan && (
        <div>
          <h3>Execution</h3>
          <p>
            {plan.orderId}: {plan.status}
            {plan.executedPrice != null && <> @ {plan.executedPrice.toFixed(4)}</>} ({plan.executedQty} qty)
            {plan.rejectionReason && <> — {plan.rejectionReason}</>}
          </p>
        </div>
      )}
      {!quote && !plan && <p>Resolved strategies report here. Push a tick first so the price feed has data.</p>}
    </section>
  );
}
