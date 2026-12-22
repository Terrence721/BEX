import Blotter from './components/Blotter';
import StrategyConsole from './components/StrategyConsole';

export default function App() {
  return (
    <div className="workbench">
      <header>
        <h1>BEX Workbench</h1>
        <p>Internal trading &amp; strategy-management surface — blotter and strategy console.</p>
      </header>
      <main className="panes">
        <Blotter />
        <StrategyConsole />
      </main>
    </div>
  );
}
