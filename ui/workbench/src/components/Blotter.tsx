import { useState } from 'react';
import { postMarketData } from '../api';
import type { TickDto } from '../types';

interface BlotterRow extends TickDto {
  seq: number;
}

// Blotter: a streaming grid of ticks. The MVP shell feeds itself from the
// market-data endpoint (the same call a real Pricing feed would use); when
// the WebSocket layer lands it replaces this source, not the grid.
export default function Blotter() {
  const [rows, setRows] = useState<BlotterRow[]>([]);
  const [last, setLast] = useState<BlotterRow | null>(null);
  const [error, setError] = useState<string | null>(null);
  // cspell:ignore EURUSD
  const [instrument, setInstrument] = useState('EURUSD');
  const [bid, setBid] = useState('1.0800');
  const [offer, setOffer] = useState('1.0804');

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
