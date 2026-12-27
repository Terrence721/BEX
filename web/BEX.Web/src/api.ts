// API client for the BEX Workbench using TanStack Query + native fetch
// All endpoints are relative to the Vite dev proxy (/api → respective Aspire service)

import type {
  SubmitOrderDto,
  OnboardClientDto,
  UpdateClientDto,
  Client,
  Order,
  ComputeQuoteRequest,
  PricingQuote,
  FxReferenceRates,
  RegisterCurrencyRequest,
  Currency,
  RegisterInstrumentRequest,
  Instrument,
  RegisterCountryRequest,
  Country,
  RegisterHolidayCalendarRequest,
  HolidayCalendar,
  SettlementInstruction,
  CreateInstructionRequest,
  FailInstructionRequest,
  TcaRecord,
  TcaSummary,
  RecordTcaRequest,
  ExecutionRequestDto,
  QuoteRequestDto,
  Quote,
  ExecutionPlan,
  TickAckDto,
  ApiError,
  OrderSide,
  ExecutionStatus,
  CheckRiskRequest,
  RiskCheck,
  RiskLimit,
  SetRiskLimitRequest,
  CalculateCapitalRequest,
  BaselIIICapital,
  RiskBreach,
  RiskStatus,
  RiskSeverity,
  PricingModel,
  SettlementStatus,
  ClientType,
  ReplaceOrderDto,
  RecordAlertRequest,
  SurveillanceAlert,
} from './types'

// Base fetch helper
export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(path, init)
  if (!res.ok) {
    const payload = (await res.json().catch(() => null)) as ApiError | null
    throw new Error(payload ? payload.error : `HTTP ${res.status}`)
  }
  // A success with no body (204, or a 2xx that returns nothing) is not an error: parsing it as
  // JSON threw "Unexpected end of JSON input", which rejected the mutation with a fake failure.
  const text = await res.text()
  if (!text) return undefined as T
  return JSON.parse(text) as T
}

// --- OMS API ---

export const oms = {
  submitOrder: (body: SubmitOrderDto) =>
    apiFetch<void>('/api/oms/orders', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }),

  cancelOrder: (orderId: string) =>
    apiFetch<void>(`/api/oms/orders/${orderId}/cancel`, { method: 'POST' }),

  replaceOrder: (orderId: string, body: ReplaceOrderDto) =>
    apiFetch<void>(`/api/oms/orders/${orderId}/replace`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getOrder: (orderId: string) => apiFetch<Order>(`/api/oms/orders/${orderId}`),

  getClientOrders: (clientId: string) => apiFetch<Order[]>(`/api/oms/clients/${clientId}/orders`),

  getClientOpenOrders: (clientId: string) => apiFetch<Order[]>(`/api/oms/clients/${clientId}/orders/open`),

  onboardClient: (body: OnboardClientDto) =>
    apiFetch<Client>('/api/oms/clients', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  updateClient: (clientId: string, body: UpdateClientDto) =>
    apiFetch<Client>(`/api/oms/clients/${clientId}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getClientsByType: (type: ClientType) => apiFetch<Client[]>(`/api/oms/clients?type=${type}`),

  getOrderExecutions: (orderId: string) => apiFetch<any[]>(`/api/oms/orders/${orderId}/executions`),

  getLatestExecution: (orderId: string) => apiFetch<any>(`/api/oms/orders/${orderId}/executions/latest`),
}

// --- Risk API ---

export const risk = {
  checkRisk: (body: CheckRiskRequest) =>
    apiFetch<RiskCheck[]>('/api/risk/check', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getChecksByOrder: (orderId: string) => apiFetch<RiskCheck[]>(`/api/risk/checks/order/${orderId}`),

  getChecksByClient: (clientId: string) => apiFetch<RiskCheck[]>(`/api/risk/checks/client/${clientId}`),

  getChecksByStatus: (status: RiskStatus) => apiFetch<RiskCheck[]>(`/api/risk/checks/status/${status}`),

  getClientLimits: (clientId: string, instrumentId?: string) =>
    apiFetch<RiskLimit[]>(`/api/risk/limits/client/${clientId}${instrumentId ? `?instrumentId=${instrumentId}` : ''}`),

  setRiskLimit: (body: SetRiskLimitRequest) =>
    apiFetch<void>('/api/risk/limits', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  removeRiskLimit: (limitId: string) =>
    apiFetch<void>(`/api/risk/limits/${limitId}`, { method: 'DELETE' }),

  calculateCapital: (body: CalculateCapitalRequest) =>
    apiFetch<BaselIIICapital>('/api/risk/capital', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getUnacknowledgedBreaches: () => apiFetch<RiskBreach[]>('/api/risk/breaches/unacknowledged'),

  getBreachesByClient: (clientId: string) => apiFetch<RiskBreach[]>(`/api/risk/breaches/client/${clientId}`),

  getBreachesBySeverity: (severity: RiskSeverity) =>
    apiFetch<RiskBreach[]>(`/api/risk/breaches/severity/${severity}`),

  acknowledgeBreach: (breachId: string) =>
    apiFetch<void>(`/api/risk/breaches/${breachId}/acknowledge`, { method: 'POST' }),
}

// --- Compliance API ---

export const compliance = {
  recordAlert: (body: RecordAlertRequest) =>
    apiFetch<SurveillanceAlert>('/api/compliance/alerts', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getUnacknowledgedAlerts: () => apiFetch<SurveillanceAlert[]>('/api/compliance/alerts/unacknowledged'),

  getAlertsByClient: (clientId: string) => apiFetch<SurveillanceAlert[]>(`/api/compliance/alerts/client/${clientId}`),

  getAlertsBySeverity: (severity: RiskSeverity) =>
    apiFetch<SurveillanceAlert[]>(`/api/compliance/alerts/severity/${severity}`),

  getAlertsByCheckType: (checkType: string) =>
    // cspell:ignore checktype
    apiFetch<SurveillanceAlert[]>(`/api/compliance/alerts/checktype/${checkType}`),

  acknowledgeAlert: (alertId: string) =>
    apiFetch<void>(`/api/compliance/alerts/${alertId}/acknowledge`, { method: 'POST' }),
}

// --- Pricing API ---

export const pricing = {
  computeQuote: (body: ComputeQuoteRequest) =>
    apiFetch<PricingQuote>('/api/pricing/quote', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getQuote: (quoteId: string) => apiFetch<PricingQuote>(`/api/pricing/quote/${quoteId}`),

  getQuotesByInstrument: (instrumentId: string) =>
    apiFetch<PricingQuote[]>(`/api/pricing/quotes/instrument/${instrumentId}`),

  getLatestQuoteByInstrument: (instrumentId: string) =>
    apiFetch<PricingQuote>(`/api/pricing/quotes/instrument/${instrumentId}/latest`),

  getQuotesByModel: (model: PricingModel) => apiFetch<PricingQuote[]>(`/api/pricing/quotes/model/${model}`),

  deleteQuote: (quoteId: string) =>
    apiFetch<void>(`/api/pricing/quote/${quoteId}`, { method: 'DELETE' }),

  getFxRates: (baseCurrency: string, quoteCurrencies: string[]) =>
    apiFetch<FxReferenceRates>(
      `/api/pricing/fx/latest?baseCurrency=${encodeURIComponent(baseCurrency)}` +
        `&${quoteCurrencies.map((c) => `quoteCurrencies=${encodeURIComponent(c)}`).join('&')}`,
    ),
}

// --- ReferenceData API ---

export const referenceData = {
  getCurrencies: () => apiFetch<Currency[]>('/api/reference-data/currencies'),

  getCurrency: (isoCode: string) => apiFetch<Currency>(`/api/reference-data/currencies/${isoCode}`),

  registerCurrency: (body: RegisterCurrencyRequest) =>
    apiFetch<Currency>('/api/reference-data/currencies', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getInstruments: () => apiFetch<Instrument[]>('/api/reference-data/instruments'),

  getInstrument: (instrumentId: string) => apiFetch<Instrument>(`/api/reference-data/instruments/${instrumentId}`),

  getInstrumentBySymbol: (symbol: string) => apiFetch<Instrument>(`/api/reference-data/instruments/symbol/${symbol}`),

  registerInstrument: (body: RegisterInstrumentRequest) =>
    apiFetch<Instrument>('/api/reference-data/instruments', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getCountries: () => apiFetch<Country[]>('/api/reference-data/countries'),

  getCountry: (isoCode: string) => apiFetch<Country>(`/api/reference-data/countries/${isoCode}`),

  registerCountry: (body: RegisterCountryRequest) =>
    apiFetch<Country>('/api/reference-data/countries', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getHolidayCalendars: () =>
    apiFetch<HolidayCalendar[]>('/api/reference-data/holiday-calendars'),

  getHolidayCalendar: (calendarCode: string) =>
    apiFetch<HolidayCalendar>(`/api/reference-data/holiday-calendars/${calendarCode}`),

  getIsBusinessDay: (calendarCode: string, date: string) =>
    apiFetch<{ calendarCode: string; date: string; isBusinessDay: boolean }>(
      `/api/reference-data/holiday-calendars/${calendarCode}/business-day/${date}`,
    ),

  registerHolidayCalendar: (body: RegisterHolidayCalendarRequest) =>
    apiFetch<HolidayCalendar>('/api/reference-data/holiday-calendars', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),
}

// --- Settlement API ---

export const settlement = {
  createInstruction: (body: CreateInstructionRequest) =>
    apiFetch<SettlementInstruction>('/api/settlement/instructions', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getInstruction: (settlementId: string) =>
    apiFetch<SettlementInstruction>(`/api/settlement/instructions/${settlementId}`),

  getInstructionsByClient: (clientId: string) =>
    apiFetch<SettlementInstruction[]>(`/api/settlement/instructions/client/${clientId}`),

  getInstructionsByTrade: (tradeId: string) =>
    apiFetch<SettlementInstruction[]>(`/api/settlement/instructions/trade/${tradeId}`),

  getInstructionsByStatus: (status: SettlementStatus) =>
    apiFetch<SettlementInstruction[]>(`/api/settlement/instructions/status/${status}`),

  getPendingInstructions: () => apiFetch<SettlementInstruction[]>('/api/settlement/instructions/pending'),

  confirmInstruction: (settlementId: string) =>
    apiFetch<void>(`/api/settlement/instructions/${settlementId}/confirm`, { method: 'POST' }),

  settleInstruction: (settlementId: string) =>
    apiFetch<void>(`/api/settlement/instructions/${settlementId}/settle`, { method: 'POST' }),

  failInstruction: (settlementId: string, body: FailInstructionRequest) =>
    apiFetch<void>(`/api/settlement/instructions/${settlementId}/fail`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),
}

// --- TCA / Analytics API ---

export const tca = {
  recordTca: (body: RecordTcaRequest) =>
    apiFetch<TcaRecord>('/api/analytics/tca', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getTcaByClient: (clientId: string) => apiFetch<TcaRecord[]>(`/api/analytics/tca/client/${clientId}`),

  getTcaSummaryByClient: (clientId: string) =>
    apiFetch<TcaSummary>(`/api/analytics/tca/client/${clientId}/summary`),

  getTcaSummaryByInstrument: (instrumentId: string) =>
    apiFetch<TcaSummary>(`/api/analytics/tca/instrument/${instrumentId}/summary`),
}

// --- StrategyEngine API ---

export const strategyEngine = {
  postMarketData: (tick: { instrumentId: string; bid: number; offer: number }) =>
    apiFetch<TickAckDto>('/api/strategy-engine/market-data', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(tick),
    }),

  requestQuote: (body: QuoteRequestDto) =>
    apiFetch<Quote>('/api/strategy-engine/quotes', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  placeExecution: (body: ExecutionRequestDto) =>
    apiFetch<ExecutionPlan>('/api/strategy-engine/executions', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  getExecutionPlan: (orderId: string) =>
    apiFetch<ExecutionPlan>(`/api/strategy-engine/executions/${orderId}`),
}

// API error type export
export type { ApiError }

// Export per-context helpers for TanStack Query keys
// The first segment of every key is the context name. TanStack matches prefixes
// structurally, so a stray leading space (' oms' vs 'oms') makes an invalidate
// miss every query under that context — the mutations succeed but nothing refreshes.
export const omsKeys = {
  all: ['oms'] as const,
  orders: (clientId?: string) => ['oms', 'orders', clientId] as const,
  order: (orderId: string) => ['oms', 'order', orderId] as const,
  clients: (type?: ClientType) => ['oms', 'clients', type] as const,
}

export const riskKeys = {
  all: ['risk'] as const,
  checks: (orderId?: string) => ['risk', 'checks', orderId] as const,
  limits: (clientId?: string, instrumentId?: string) => ['risk', 'limits', clientId, instrumentId] as const,
  breaches: (clientId?: string) => ['risk', 'breaches', clientId] as const,
  breach: (breachId: string) => ['risk', 'breach', breachId] as const,
}

export const complianceKeys = {
  all: ['compliance'] as const,
  alerts: () => ['compliance', 'alerts'] as const,
  clientAlerts: (clientId: string) => ['compliance', 'clientAlerts', clientId] as const,
  severityAlerts: (severity: RiskSeverity) => ['compliance', 'severityAlerts', severity] as const,
}

export const pricingKeys = {
  all: ['pricing'] as const,
  quotesByModel: (model?: PricingModel) => ['pricing', 'model', model] as const,
  quotesByInstrument: (instrumentId?: string) => ['pricing', 'instrument', instrumentId] as const,
  fxRates: (baseCurrency: string, quoteCurrencies: string[]) =>
    ['pricing', 'fxRates', baseCurrency, ...quoteCurrencies] as const,
}

export const referenceDataKeys = {
  all: ['referenceData'] as const,
  currencies: () => ['referenceData', 'currencies'] as const,
  countries: () => ['referenceData', 'countries'] as const,
  instruments: () => ['referenceData', 'instruments'] as const,
  holidayCalendars: () => ['referenceData', 'holidayCalendars'] as const,
}

export const settlementKeys = {
  all: ['settlement'] as const,
  instructions: (clientId?: string) => ['settlement', 'instructions', clientId] as const,
  instruction: (settlementId: string) => ['settlement', 'instruction', settlementId] as const,
}

export const tcaKeys = {
  all: ['tca'] as const,
  byClient: (clientId: string) => ['tca', 'byClient', clientId] as const,
  summary: (clientId: string) => ['tca', 'summary', clientId] as const,
}

export const strategyEngineKeys = {
  all: ['strategyEngine'] as const,
  marketData: () => ['strategyEngine', 'marketData'] as const,
  quotes: () => ['strategyEngine', 'quotes'] as const,
  executions: () => ['strategyEngine', 'executions'] as const,
}

// Re-export types that components will likely need
export type { OrderSide, ExecutionStatus }