import { useState } from 'react';
import Blotter from './components/Blotter';
import StrategyConsole from './components/StrategyConsole';
import RiskBreaches from './components/RiskBreaches';

type Tab = 'blotter' | 'strategies' | 'risk';

export default function App() {
  const [tab, setTab] = useState<Tab>('blotter');

  return (
    <div className="workbench">
      <header>
        <h1>BEX Workbench</h1>
        <p>Internal trading &amp; strategy-management surface — blotter, strategy console, and risk monitoring.</p>
        <nav>
          <button className={tab === 'blotter' ? 'active' : ''} onClick={() => setTab('blotter')}>
            Blotter
          </button>
          <button className={tab === 'strategies' ? 'active' : ''} onClick={() => setTab('strategies')}>
            Strategies
          </button>
          <button className={tab === 'risk' ? 'active' : ''} onClick={() => setTab('risk')}>
            Risk
          </button>
        </nav>
      </header>
      <main className="panes">
        {tab === 'blotter' && <Blotter />}
        {tab === 'strategies' && <StrategyConsole />}
        {tab === 'risk' && <RiskBreaches />}
      </main>
    </div>
  );
}
