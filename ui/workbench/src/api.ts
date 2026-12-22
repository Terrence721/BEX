import type {
  ApiError,
  ExecutionPlan,
  ExecutionRequestDto,
  Quote,
  QuoteRequestDto,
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

export const postMarketData = (tick: TickDto) => post<void>('/api/market-data', tick);

export const requestQuote = (req: QuoteRequestDto) => post<Quote>('/api/quotes', req);

export const requestExecution = (req: ExecutionRequestDto) =>
  post<ExecutionPlan>('/api/executions', req);
