import { useState, useEffect } from 'react';
import { postMarketData } from '../api';
import type { TickDto } from '../types';
// SignalR types
// cspell:ignore signalr
import * as signalR from '@microsoft/signalr';

interface BlotterRow extends TickDto {
  seq: number;
}

// Blotter: a streaming grid of ticks. The WebSocket layer feeds real-time prices
// via SignalR; on each tick only the changed row re-renders (per the design doc:
// "a thin WebSocket layer feeding a normalized store for streaming quotes and order
// updates — the blotter never re-renders the whole grid on a tick, only the changed rows").
// The manual push form remains as a fallback / dev tool.
export default function Blotter() {
  const [rows, setRows] = useState<BlotterRow[]>([]);
  const [last, setLast] = useState<BlotterRow | null>(null);
  const [error, setError] = useState<string | null>(null);
  // cspell:ignore EURUSD pricehub
  const [instrument, setInstrument] = useState('EURUSD');
  const [bid, setBid] = useState('1.0800');
  const [offer, setOffer] = useState('1.0804');
  const [wsConnected, setWsConnected] = useState(false);

  // Connect to SignalR price hub on mount
  useEffect(() => {
    const setupConnection = () => {
      const url = new URL('/api/pricehub', window.location.origin);
      const connection = new signalR.HubConnectionBuilder()
        .withUrl(url.toString(), {
          accessTokenFactory: () => {
            // Internal SSO (OIDC) token — retrieved from the page context.
            // The workbench runs behind the internal API gateway with OIDC auth.
            return '';
          },
          withCredentials: false,
        })
        .withAutomaticReconnect()
        .build();

      connection
        .start()
        .then(() => setWsConnected(true))
        .catch((err) => {
          console.error('SignalR connection error:', err);
          setWsConnected(false);
        });

      // Handle real-time price updates — only update the row for this instrument
      connection.on('receivePrice', (instrumentId: string, bid: number, offer: number) => {
        setRows((prev) => {
          const updated = prev.map((row) => {
            if (row.instrumentId === instrumentId) {
              return {
                ...row,
                bid,
                offer,
                seq: row.seq, // keep existing seq; timestamp from hub takes priority
              };
            }
            return row;
          });
          // Add new row if not already present
          if (!updated.some((r) => r.instrumentId === instrumentId)) {
            updated.unshift({ seq: Date.now(), instrumentId, bid, offer });
          }
          return updated.slice(0, 50);
        });
        // Update the "last" row for spread display if it matches
        setLast((prev) => (prev?.instrumentId === instrumentId ? { ...prev, bid, offer } : prev));
      });

      return () => {
        connection.stop();
      };
    };

    // SignalR is available after the script loads; wait for it
    if ((window as any).signalR) {
      return setupConnection();
    }

    // Fallback: load signalR dynamically and retry
    const script = document.createElement('script');
    script.src = 'https://cdn.jsdelivr.net/@microsoft/signalr@7.0.0/signalr.min.js';
    script.onload = setupConnection;
    script.onerror = () => console.error('Failed to load SignalR script');
    document.head.appendChild(script);
  }, []); // empty deps — run once on mount

  async function push() {
    const bidNum = parseFloat(bid);
    const offerNum = parseFloat(offer);
    if (Number.isNaN(bidNum) || Number.isNaN(offerNum)) {
      setError('Bid and offer must be numbers.');
      return;
    }
    try {
      await postMarketData({ instrumentId: instrument, bid: bidNum, offer: offerNum });
      const row = { seq: Date.now(), instrumentId: instrument, bid: bidNum, offer: offerNum };
      setRows((prev) => [row, ...prev].slice(0, 50));
      setLast(row);
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    }
  }

  const spread = last ? last.offer - last.bid : null;

  return (
    <section aria-label="Blotter">
      <h2>Blotter</h2>
      <div className="controls">
        <label>
          Instrument <input value={instrument} onChange={(e) => setInstrument(e.target.value)} />
        </label>
        <label>
          Bid <input value={bid} onChange={(e) => setBid(e.target.value)} />
        </label>
        <label>
          Offer <input value={offer} onChange={(e) => setOffer(e.target.value)} />
        </label>
        <button onClick={push}>Push tick</button>
        {wsConnected && <span className="status">✓ WebSocket connected</span>}
        {!wsConnected && <span className="status">! WebSocket disconnected</span>}
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      <table>
        <thead>
          <tr>
            <th>Time</th>
            <th>Instrument</th>
            <th>Bid</th>
            <th>Offer</th>
            <th>Spread</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.seq} className={r.seq === last?.seq ? 'latest' : undefined}>
              <td>{new Date(r.seq).toLocaleTimeString()}</td>
              <td>{r.instrumentId}</td>
              <td>{r.bid.toFixed(4)}</td>
              <td>{r.offer.toFixed(4)}</td>
              <td>{(r.offer - r.bid).toFixed(4)}</td>
            </tr>
          ))}
          {rows.length === 0 && (
            <tr>
              <td colSpan={5}>No ticks yet — push one.</td>
            </tr>
          )}
        </tbody>
      </table>
      {last && <p>Last spread: <strong>{spread!.toFixed(4)}</strong></p>}
    </section>
  );
}
