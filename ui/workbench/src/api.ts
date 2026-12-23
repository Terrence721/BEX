import type {
  ApiError,
  ExecutionPlan,
  ExecutionRequestDto,
  Quote,
  QuoteRequestDto,
  RecordTcaRequest,
  TcaRecord,
  TcaSummary,
  TickDto,
} from './types';

async function post<T>(path: string, body: unknown): Promise<T> {
  const res = await fetch(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!res.ok) {
    const payload = (await res.json().catch(() => null)) as ApiError | null;
    throw new Error(payload ? payload.error : `HTTP ${res.status}`);
  }
  return res.json() as Promise<T>;
}

async function get<T>(path: string): Promise<T> {
  const res = await fetch(path);
  if (!res.ok) {
    const payload = (await res.json().catch(() => null)) as ApiError | null;
    throw new Error(payload ? payload.error : `HTTP ${res.status}`);
  }
  return res.json() as Promise<T>;
}

export const postMarketData = (tick: TickDto) => post<void>('/api/market-data', tick);

export const requestQuote = (req: QuoteRequestDto) => post<Quote>('/api/quotes', req);

export const requestExecution = (req: ExecutionRequestDto) =>
  post<ExecutionPlan>('/api/executions', req);

// Analytics.Api (Phase 6.1) — TCA recording and per-client/instrument summaries.
// The workbench proxy routes /api/analytics at the Analytics.Api (see vite.config.ts).
export const recordTca = (req: RecordTcaRequest) => post<TcaRecord>('/api/analytics/tca', req);

export const getTcaByClient = (clientId: string) =>
  get<TcaRecord[]>(`/api/analytics/tca/client/${encodeURIComponent(clientId)}`);

export const getTcaSummaryByClient = (clientId: string) =>
  get<TcaSummary>(`/api/analytics/tca/client/${encodeURIComponent(clientId)}/summary`);

export const getTcaSummaryByInstrument = (instrumentId: string) =>
  get<TcaSummary>(`/api/analytics/tca/instrument/${encodeURIComponent(instrumentId)}/summary`);
