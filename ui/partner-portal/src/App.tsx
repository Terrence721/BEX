import { useState } from 'react';

type Tab = 'overview' | 'quotes' | 'orders';

export default function App() {
  const [tab, setTab] = useState<Tab>('overview');

  return (
    <div className="app">
      <header className="header">
        <h1>BEX Partner Portal</h1>
        <nav>
          <button className={tab === 'overview' ? 'active' : ''} onClick={() => setTab('overview')}>
            Overview
          </button>
          <button className={tab === 'quotes' ? 'active' : ''} onClick={() => setTab('quotes')}>
            Quotes
          </button>
          <button className={tab === 'orders' ? 'active' : ''} onClick={() => setTab('orders')}>
            Orders
          </button>
        </nav>
      </header>
      <main>
        {tab === 'overview' && <Overview />}
        {tab === 'quotes' && <Quotes />}
        {tab === 'orders' && <Orders />}
      </main>
    </div>
  );
}

function Overview() {
  return (
    <section>
      <h2>Welcome, partner</h2>
      <p>Sandbox environment. Submit quotes and track orders via the tabs above.</p>
    </section>
  );
}

function Quotes() {
  const [result, setResult] = useState<string>('');
  const submit = async () => {
    setResult('Requesting quote…');
    try {
      const res = await fetch('/api/quotes', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        // cspell:ignore EURUSD
        body: JSON.stringify({ clientId: 'partner-1', instrument: 'EURUSD', side: 'Buy', quantity: 100000 }),
      });
      const data = await res.json();
      setResult(JSON.stringify(data, null, 2));
    } catch (e) {
      setResult(String(e));
    }
  };
  return (
    <section>
      <button onClick={submit}>Request EURUSD quote</button>
      <pre>{result}</pre>
    </section>
  );
}

function Orders() {
  return (
    <section>
      <p>Order blotter (sandbox) — coming soon.</p>
    </section>
  );
}