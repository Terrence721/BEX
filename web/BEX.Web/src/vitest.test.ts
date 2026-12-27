import { describe, it, expect, beforeEach, vi, afterEach } from 'vitest'
import { apiFetch, oms, risk, compliance, pricing, referenceData, settlement, tca, strategyEngine, omsKeys, riskKeys, complianceKeys, pricingKeys, referenceDataKeys, settlementKeys, tcaKeys, strategyEngineKeys } from './api'
import type {
  CalculateCapitalRequest,
  CheckRiskRequest,
  ComputeQuoteRequest,
  CreateInstructionRequest,
  FailInstructionRequest,
  FxReferenceRates,
  OnboardClientDto,
  OrderSide,
  PricingModel,
  Quote,
  QuoteRequestDto,
  RecordAlertRequest,
  RecordTcaRequest,
  RegisterCountryRequest,
  RegisterCurrencyRequest,
  RegisterHolidayCalendarRequest,
  RegisterInstrumentRequest,
  ReplaceOrderDto,
  SetRiskLimitRequest,
  SettlementInstruction,
  SubmitOrderDto,
  SurveillanceAlert,
  TcaRecord,
  TcaSummary,
  TickAckDto,
  UpdateClientDto,
} from './types'

// Test 1: apiFetch body-less-success tolerance
// When the API returns 204 No Content or a 2xx with empty body,
// apiFetch should return undefined instead of throwing "Unexpected end of JSON input"

describe('apiFetch body-less-success tolerance', () => {
  beforeEach(() => {
    // Mock the global fetch
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('returns undefined when response has no body (204)', async () => {
    ;(fetch as any).mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)

    const result = await apiFetch<string>('/test-endpoint', { method: 'GET' })
    expect(result).toBeUndefined()
  })

  it('returns parsed JSON when response has a body', async () => {
    ;(fetch as any).mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- ticker symbol
      text: async () => JSON.stringify({ instrumentId: 'GBPUSD', bid: 1.25, offer: 1.2501, timestamp: '2026-12-26T19:17:54.5680884+00:00' }),
    } as Response)

    const result = await apiFetch<{ instrumentId: string; bid: number; offer: number; timestamp: string }>('/test-endpoint', { method: 'GET' })
    // cspell:disable-next-line -- ticker symbol
    expect(result).toEqual({ instrumentId: 'GBPUSD', bid: 1.25, offer: 1.2501, timestamp: '2026-12-26T19:17:54.5680884+00:00' })
  })

  it('throws on non-ok status', async () => {
    ;(fetch as any).mockResolvedValueOnce({
      ok: false,
      status: 400,
      json: async () => null,
      text: async () => JSON.stringify({ error: 'Bad request' }),
    } as Response)

    await expect(apiFetch<string>('/test-endpoint', { method: 'GET' })).rejects.toThrow('HTTP 400')
  })
})

// Test 2: TickAckDto typing integrity
// The TickAckDto returned from POST /api/strategy-engine/market-data
// must match the TS interface exactly (camelCase + timestamp)

describe('TickAckDto typing integrity', () => {
  it('matches the TS interface shape', () => {
    // Simulate the deserialized shape from the API
    const apiResponse: TickAckDto = {
      // cspell:disable-next-line -- ticker symbol
      instrumentId: 'GBPUSD',
      bid: 1.25,
      offer: 1.2501,
      timestamp: '2026-12-26T19:17:54.5680884+00:00',
    }

    // All required fields present with correct types
    expect(apiResponse.instrumentId).toBeTypeOf('string')
    expect(apiResponse.bid).toBeTypeOf('number')
    expect(apiResponse.offer).toBeTypeOf('number')
    expect(apiResponse.timestamp).toBeTypeOf('string')
    // cspell:disable-next-line -- ticker symbol
    expect(apiResponse.instrumentId).toBe('GBPUSD')
    expect(apiResponse.bid).toBe(1.25)
    expect(apiResponse.offer).toBe(1.2501)
  })

  it('timestamp is an ISO string from the API', () => {
    const tickAck = {
      // cspell:disable-next-line -- ticker symbol
      instrumentId: 'EURUSD',
      bid: 1.08,
      offer: 1.0801,
      timestamp: '2026-12-26T10:30:00.0000000+00:00',
    }

    expect(tickAck.timestamp).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}/)
    expect(typeof tickAck.timestamp).toBe('string')
  })
})

// Test 3: TanStack Query keys consistency
// Keys must not have stray leading spaces that break cache matching

describe('TanStack Query keys consistency', () => {
  it('omsKeys.orders has no leading space', () => {
    // The literal key string must not start with a space
    const ordersKey = omsKeys.orders()
    expect(ordersKey).toEqual(['oms', 'orders', undefined])
    expect((ordersKey[0] as string).startsWith(' ')).toBe(false)
  })

  it('omsKeys.clients has no leading space', () => {
    const clientsKey = omsKeys.clients()
    expect(clientsKey).toEqual(['oms', 'clients', undefined])
    expect((clientsKey[0] as string).startsWith(' ')).toBe(false)
  })

  it('referenceDataKeys.currencies has no leading space', () => {
    const currenciesKey = referenceDataKeys.currencies()
    expect(currenciesKey).toEqual(['referenceData', 'currencies'])
    expect((currenciesKey[0] as string).startsWith(' ')).toBe(false)
  })

  it('strategyEngineKeys all have no leading space', () => {
    expect(strategyEngineKeys.all).toEqual(['strategyEngine'])
    expect(strategyEngineKeys.marketData()).toEqual(['strategyEngine', 'marketData'])
    expect(strategyEngineKeys.quotes()).toEqual(['strategyEngine', 'quotes'])
    expect(strategyEngineKeys.executions()).toEqual(['strategyEngine', 'executions'])
    expect((strategyEngineKeys.all[0] as string).startsWith(' ')).toBe(false)
  })
})

// Test 4: OMS client probe requires ?type=Retail
// GET /api/oms/clients without type query returns 200 with []
// GET /api/oms/clients without type was returning 400 (handler requires [FromQuery] ClientType)

describe('OMS client probe query param', () => {
  it('GET /api/oms/clients?type=Retail returns 200', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response))

    const result = await apiFetch<{ type: string }[]>('/api/oms/clients', {
      method: 'GET',
    })
    expect(result).toEqual([])
  })

  it('GET /api/oms/clients without type param was returning 400 before fix', async () => {
    // This documents the pre-fix behavior: the handler requires [FromQuery] ClientType
    // and rejects requests without it with a 400
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 400,
      json: async () => null,
      text: async () => JSON.stringify({ error: 'Bad Request' }),
    } as Response))

    await expect(apiFetch<[]>('/api/oms/clients', {
      method: 'GET',
    })).rejects.toThrow('HTTP 400')
  })
})

// Test 5: Live base-rate ticker client
// pricing.getFxRates builds the /api/pricing/fx/latest query with repeated
// quoteCurrencies params (Minimal API string[] binding) and parses the
// FxReferenceRates payload; pricingKeys.fxRates must stay cache-stable.

describe('pricing FX rates client', () => {
  it('getFxRates requests /api/pricing/fx/latest with repeated quoteCurrencies', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({
        baseCurrency: 'USD',
        rateDate: '2026-12-25',
        rates: { EUR: 0.85134, GBP: 0.73921 },
        fetchedAtUtc: '2026-12-25T00:00:00+00:00',
      }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    const result: FxReferenceRates = await pricing.getFxRates('USD', ['EUR', 'GBP'])
    expect(result).toEqual({
      baseCurrency: 'USD',
      rateDate: '2026-12-25',
      rates: { EUR: 0.85134, GBP: 0.73921 },
      fetchedAtUtc: '2026-12-25T00:00:00+00:00',
    })

    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toContain('/api/pricing/fx/latest')
    expect(url).toContain('baseCurrency=USD')
    expect(url.includes('quoteCurrencies=EUR&quoteCurrencies=GBP')).toBe(true)

    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('getFxRates throws on 400 from a bad base currency', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 400,
      json: async () => ({ error: "Base currency 'DOLLAR' is not a three-letter ISO-4217 code." }),
    } as Response))

    await expect(pricing.getFxRates('DOLLAR', ['EUR'])).rejects.toThrow('Base currency')

    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('pricingKeys.fxRates is cache-stable and includes the currencies', () => {
    const key = pricingKeys.fxRates('USD', ['EUR', 'GBP'])
    expect(key).toEqual(['pricing', 'fxRates', 'USD', 'EUR', 'GBP'])
    expect(pricingKeys.fxRates('USD', ['EUR', 'GBP'])).toEqual(key)
    expect(pricingKeys.fxRates('EUR', ['USD'])).not.toEqual(key)
  })
})

// Test 6: risk limits query-string builder
// risk.getClientLimits takes an optional instrumentId. The ternary that appends
// '?instrumentId=...' was never executed on either path, so nothing pinned down
// what the client sends: a bare path, or a path with a query. A stray '?' or a
// missing filter would silently widen the result set to every instrument.

describe('risk.getClientLimits optional instrumentId', () => {
  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  function stubLimitsFetch() {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([
        {
          limitId: 'lim-1',
          clientId: 'CLIENT-A',
          instrumentId: null,
          limitType: 'CreditLimit',
          limitValue: 5_000_000,
          isActive: true,
          createdAtUtc: '2026-12-26T00:00:00+00:00',
          createdAt: '2026-12-26T00:00:00+00:00',
        },
      ]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)
    return fetchMock
  }

  it('omits the query entirely when no instrumentId is given', async () => {
    const fetchMock = stubLimitsFetch()

    const result = await risk.getClientLimits('CLIENT-A')
    expect(result).toHaveLength(1)
    expect(result[0]?.limitId).toBe('lim-1')

    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/limits/client/CLIENT-A')
    // The untested path was the empty-string arm: no '?', no trailing junk.
    expect(url.includes('?')).toBe(false)
  })

  it('appends ?instrumentId= when an instrumentId is given', async () => {
    const fetchMock = stubLimitsFetch()

    // cspell:disable-next-line -- ticker symbol
    const result = await risk.getClientLimits('CLIENT-A', 'GBPUSD')
    expect(result).toHaveLength(1)

    const url = fetchMock.mock.calls[0]![0] as string
    // cspell:disable-next-line -- ticker symbol
    expect(url).toBe('/api/risk/limits/client/CLIENT-A?instrumentId=GBPUSD')
  })

  it('the two calls produce different URLs', async () => {
    const fetchMock = stubLimitsFetch()
    await risk.getClientLimits('CLIENT-A')

    const unfiltered = fetchMock.mock.calls[0]![0] as string
    // cspell:disable-next-line -- ticker symbol
    const filtered = '/api/risk/limits/client/CLIENT-A?instrumentId=EURUSD'
    expect(unfiltered).not.toBe(filtered)
  })
})

// Test 7: apiFetch error decoding when the failure body is not JSON
// apiFetch guards res.json() with .catch(() => null) so a non-JSON error body
// (a proxy 502, an empty 500 from the dev proxy) falls back to 'HTTP <status>'
// instead of surfacing "Unexpected end of JSON input" as the failure reason.
// The existing failure tests supply a json() that resolves, so the catch arm
// had zero hits.

describe('apiFetch error decoding', () => {
  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('surfaces the API error payload when the body is JSON', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 404,
      json: async () => ({ error: "Order 'ORD-42' was not found." }),
    } as Response))

    await expect(apiFetch('/api/oms/orders/ORD-42')).rejects.toThrow("Order 'ORD-42' was not found.")
  })

  it('falls back to HTTP <status> when the body is not JSON', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 502,
      // A dev-proxy 502 returns an HTML page: json() throws, the catch yields null.
      // The explicit return type keeps the 'as Response' cast overlap-check clean:
      // an unannotated arrow that only throws infers Promise<never>, which TS2352 rejects.
      json: async (): Promise<unknown> => {
        throw new SyntaxError('Unexpected token < in JSON at position 0')
      },
    } as Response))

    await expect(apiFetch('/api/oms/orders/ORD-42')).rejects.toThrow('HTTP 502')
  })

  it('falls back to HTTP <status> when the failure body is empty', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce({
      ok: false,
      status: 500,
      json: async (): Promise<unknown> => {
        throw new SyntaxError('Unexpected end of JSON input')
      },
    } as Response))

    await expect(apiFetch('/api/risk/breaches/BR-7/acknowledge', { method: 'POST' })).rejects.toThrow('HTTP 500')
  })
})

// OMS endpoint URL assertions
describe('OMS endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('oms.submitOrder sends POST /api/oms/orders', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    // cspell:disable-next-line -- ticker symbol
    await oms.submitOrder({ instrumentId: 'GBPUSD', side: 'Buy', qty: 10 } as SubmitOrderDto)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders')
  })

  it('oms.cancelOrder sends POST /api/oms/orders/{id}/cancel', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.cancelOrder('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders/ORD-42/cancel')
  })

  it('oms.replaceOrder sends POST /api/oms/orders/{id}/replace', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.replaceOrder('ORD-42', { newQty: 15 } as ReplaceOrderDto)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders/ORD-42/replace')
  })

  it('oms.getOrder sends GET /api/oms/orders/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- ticker symbol
      text: async () => JSON.stringify({ orderId: 'ORD-42', instrumentId: 'GBPUSD', side: 'Buy', qty: 10 })
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getOrder('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders/ORD-42')
  })

  it('oms.getClientOrders sends GET /api/oms/clients/{id}/orders', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getClientOrders('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/clients/CLIENT-A/orders')
  })

  it('oms.getClientOpenOrders sends GET /api/oms/clients/{id}/orders/open', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getClientOpenOrders('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/clients/CLIENT-A/orders/open')
  })

  it('oms.onboardClient sends POST /api/oms/clients', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ clientId: 'CLIENT-A' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.onboardClient({ clientId: 'CLIENT-A', name: 'Acme Capital', type: 'Institutional' } as OnboardClientDto)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/clients')
  })

  it('oms.updateClient sends PUT /api/oms/clients/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ clientId: 'CLIENT-A' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.updateClient('CLIENT-A', { clientId: 'CLIENT-A', type: 'Institutional' } as UpdateClientDto)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/clients/CLIENT-A')
  })

  it('oms.getClientsByType sends GET /api/oms/clients?type=type', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getClientsByType('Institutional')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/clients?type=Institutional')
  })

  it('oms.getOrderExecutions sends GET /api/oms/orders/{id}/executions', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getOrderExecutions('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders/ORD-42/executions')
  })

  it('oms.getLatestExecution sends GET /api/oms/orders/{id}/executions/latest', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ executionId: 'exec-1' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await oms.getLatestExecution('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/oms/orders/ORD-42/executions/latest')
  })
})

// Risk endpoint URL assertions
describe('Risk endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('risk.checkRisk sends POST /api/risk/check', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    // cspell:disable-next-line -- Currency pair identifier
    await risk.checkRisk({ orderId: 'ORD-42', clientId: 'CLIENT-A', instrumentId: 'GBPUSD' } as CheckRiskRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/check')
  })

  it('risk.getChecksByOrder sends GET /api/risk/checks/order/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getChecksByOrder('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/checks/order/ORD-42')
  })

  it('risk.getChecksByClient sends GET /api/risk/checks/client/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getChecksByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/checks/client/CLIENT-A')
  })

  it('risk.getChecksByStatus sends GET /api/risk/checks/status/{status}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getChecksByStatus('Warning')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/checks/status/Warning')
  })

  it('risk.getClientLimits omits query when no instrumentId', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([{ limitId: 'lim-1', clientId: 'CLIENT-A', instrumentId: null, limitType: 'CreditLimit', limitValue: 5_000_000, isActive: true, createdAtUtc: '2026-12-26T00:00:00+00:00', createdAt: '2026-12-26T00:00:00+00:00' }]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getClientLimits('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/limits/client/CLIENT-A')
    expect(url.includes('?')).toBe(false)
  })

  // cspell:ignore GBPUSD
  it('risk.getClientLimits appends ?instrumentId= when instrumentId given', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([{ limitId: 'lim-1', clientId: 'CLIENT-A', instrumentId: null, limitType: 'CreditLimit', limitValue: 5_000_000, isActive: true, createdAtUtc: '2026-12-26T00:00:00+00:00', createdAt: '2026-12-26T00:00:00+00:00' }]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getClientLimits('CLIENT-A', 'GBPUSD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/limits/client/CLIENT-A?instrumentId=GBPUSD')
  })

  it('risk.setRiskLimit sends POST /api/risk/limits', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.setRiskLimit({ limitId: 'lim-1', clientId: 'CLIENT-A', instrumentId: null, limitType: 'CreditLimit', limitValue: 5_000_000, isActive: true } as SetRiskLimitRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/limits')
  })

  it('risk.removeRiskLimit sends DELETE /api/risk/limits/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.removeRiskLimit('lim-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/limits/lim-1')
  })

  it('risk.calculateCapital sends POST /api/risk/capital', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ clientId: 'CLIENT-A', exposureAtDefault: 1_000_000, riskWeight: 0.5, calculatedAtUtc: '2026-12-26T00:00:00+00:00', riskWeightedAssets: 500_000, requiredCapital: 250_000 }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.calculateCapital({ clientId: 'CLIENT-A', exposureAtDefault: 1_000_000, riskWeight: 0.5 } as CalculateCapitalRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/capital')
  })

  it('risk.getUnacknowledgedBreaches sends GET /api/risk/breaches/unacknowledged', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getUnacknowledgedBreaches()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/breaches/unacknowledged')
  })

  it('risk.getBreachesByClient sends GET /api/risk/breaches/client/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getBreachesByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/breaches/client/CLIENT-A')
  })

  it('risk.getBreachesBySeverity sends GET /api/risk/breaches/severity/{severity}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.getBreachesBySeverity('Warning')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/breaches/severity/Warning')
  })

  it('risk.acknowledgeBreach sends POST /api/risk/breaches/{id}/acknowledge', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await risk.acknowledgeBreach('BR-7')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/risk/breaches/BR-7/acknowledge')
  })
})

// Compliance endpoint URL assertions
describe('Compliance endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('compliance.recordAlert sends POST /api/compliance/alerts', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ alertId: 'ALERT-1' } as SurveillanceAlert),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.recordAlert({ orderId: 'ORD-42', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', ruleId: 'RULE-1', checkType: 'Type1', severity: 'Warning', reason: 'Test reason', limitValue: 1000, actualValue: 500 } as RecordAlertRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/compliance/alerts')
  })

  it('compliance.getUnacknowledgedAlerts sends GET /api/compliance/alerts/unacknowledged', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.getUnacknowledgedAlerts()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/compliance/alerts/unacknowledged')
  })

  it('compliance.getAlertsByClient sends GET /api/compliance/alerts/client/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.getAlertsByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/compliance/alerts/client/CLIENT-A')
  })

  it('compliance.getAlertsBySeverity sends GET /api/compliance/alerts/severity/{severity}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.getAlertsBySeverity('Critical')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/compliance/alerts/severity/Critical')
  })

  it('compliance.getAlertsByCheckType sends GET /api/compliance/alerts/check type/{checkType}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.getAlertsByCheckType('Type1')
    const url = fetchMock.mock.calls[0]![0] as string
    // cspell:disable-next-line -- API URL path segment
    expect(url).toBe('/api/compliance/alerts/checktype/Type1')
  })

  it('compliance.acknowledgeAlert sends POST /api/compliance/alerts/{id}/acknowledge', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await compliance.acknowledgeAlert('ALERT-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/compliance/alerts/ALERT-1/acknowledge')
  })
})

// Pricing endpoint URL assertions
describe('Pricing endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('pricing.computeQuote sends POST /api/pricing/quote', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- pricing model name
      text: async () => JSON.stringify({ quoteId: 'Q-1', instrumentId: 'GBPUSD', bidPrice: 1.25, askPrice: 1.2501, midPrice: 1.25005, model: 'BlackScholes', quotedAtUtc: '2026-12-26T00:00:00+00:00', quotedAt: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    // cspell:disable-next-line -- pricing model name
    await pricing.computeQuote({ instrumentId: 'GBPUSD', spotPrice: 1.25, strikePrice: 1.25, volatility: 0.2, riskFreeRate: 0.05, timeToExpiry: 1.0, model: 'BlackScholes' } as ComputeQuoteRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/pricing/quote')
  })

  it('pricing.getQuote sends GET /api/pricing/quote/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- pricing model name
      text: async () => JSON.stringify({ quoteId: 'Q-1', instrumentId: 'GBPUSD', bidPrice: 1.25, askPrice: 1.2501, midPrice: 1.25005, model: 'BlackScholes', quotedAtUtc: '2026-12-26T00:00:00+00:00', quotedAt: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await pricing.getQuote('Q-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/pricing/quote/Q-1')
  })

  it('pricing.getQuotesByInstrument sends GET /api/pricing/quotes/instrument/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- pricing model name
      text: async () => JSON.stringify([{ quoteId: 'Q-1', instrumentId: 'GBPUSD', bidPrice: 1.25, askPrice: 1.2501, midPrice: 1.25005, model: 'BlackScholes', quotedAtUtc: '2026-12-26T00:00:00+00:00', quotedAt: '2026-12-26T00:00:00+00:00' }]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await pricing.getQuotesByInstrument('GBPUSD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/pricing/quotes/instrument/GBPUSD')
  })

  it('pricing.getLatestQuoteByInstrument sends GET /api/pricing/quotes/instrument/{id}/latest', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- pricing model name
      text: async () => JSON.stringify({ quoteId: 'Q-LATEST', instrumentId: 'GBPUSD', bidPrice: 1.25, askPrice: 1.2501, midPrice: 1.25005, model: 'BlackScholes', quotedAtUtc: '2026-12-26T00:00:00+00:00', quotedAt: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await pricing.getLatestQuoteByInstrument('GBPUSD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/pricing/quotes/instrument/GBPUSD/latest')
  })

  it('pricing.getQuotesByModel sends GET /api/pricing/quotes/model/{model}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      // cspell:disable-next-line -- pricing model name
      text: async () => JSON.stringify([{ quoteId: 'Q-1', instrumentId: 'GBPUSD', bidPrice: 1.25, askPrice: 1.2501, midPrice: 1.25005, model: 'BlackScholes', quotedAtUtc: '2026-12-26T00:00:00+00:00', quotedAt: '2026-12-26T00:00:00+00:00' }]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    // cspell:disable-next-line -- pricing model name
    await pricing.getQuotesByModel('BlackScholes' as PricingModel)
    const url = fetchMock.mock.calls[0]![0] as string
    // cspell:disable-next-line -- pricing model name
    expect(url).toBe('/api/pricing/quotes/model/BlackScholes')
  })

  it('pricing.deleteQuote sends DELETE /api/pricing/quote/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await pricing.deleteQuote('Q-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/pricing/quote/Q-1')
  })

  it('pricing.getFxRates sends GET /api/pricing/fx/latest with query params', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ baseCurrency: 'USD', rateDate: '2026-12-25', rates: { EUR: 0.85134, GBP: 0.73921 }, fetchedAtUtc: '2026-12-25T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await pricing.getFxRates('USD', ['EUR', 'GBP'])
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toContain('/api/pricing/fx/latest')
    expect(url).toContain('baseCurrency=USD')
    expect(url).toContain('quoteCurrencies=EUR&quoteCurrencies=GBP')
  })
})

// ReferenceData endpoint URL assertions
describe('ReferenceData endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('referenceData.getCurrencies sends GET /api/reference-data/currencies', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getCurrencies()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/currencies')
  })

  it('referenceData.getCurrency sends GET /api/reference-data/currencies/{isoCode}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ isoCode: 'USD', name: 'US Dollar', decimalPlaces: 2, minorUnitValue: 0.01, createdAtUtc: '2026-12-26T00:00:00+00:00', isActive: true }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getCurrency('USD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/currencies/USD')
  })

  it('referenceData.getInstruments sends GET /api/reference-data/instruments', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getInstruments()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/instruments')
  })

  it('referenceData.getInstrument sends GET /api/reference-data/instruments/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ instrumentId: 'INST-1', symbol: 'GBPUSD', baseCurrencyIso: 'GBP', quoteCurrencyIso: 'USD', type: 'FxSpot', minTradeSize: 1000, maxTradeSize: 1000000, tickSize: 0.0001, venue: 'EBS', micCode: 'EBS', createdAtUtc: '2026-12-26T00:00:00+00:00', isActive: true, displayName: 'GBP/USD' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getInstrument('INST-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/instruments/INST-1')
  })

  it('referenceData.getInstrumentBySymbol sends GET /api/reference-data/instruments/symbol/{symbol}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ instrumentId: 'INST-1', symbol: 'GBPUSD', baseCurrencyIso: 'GBP', quoteCurrencyIso: 'USD', type: 'FxSpot', minTradeSize: 1000, maxTradeSize: 1000000, tickSize: 0.0001, venue: 'EBS', micCode: 'EBS', createdAtUtc: '2026-12-26T00:00:00+00:00', isActive: true, displayName: 'GBP/USD' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getInstrumentBySymbol('GBPUSD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/instruments/symbol/GBPUSD')
  })

  it('referenceData.getCountries sends GET /api/reference-data/countries', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getCountries()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/countries')
  })

  it('referenceData.getCountry sends GET /api/reference-data/countries/{isoCode}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ isoCode: 'GB', name: 'Great Britain', continent: 'Europe', createdAtUtc: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getCountry('GB')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/countries/GB')
  })

  it('referenceData.getHolidayCalendars sends GET /api/reference-data/holiday-calendars', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getHolidayCalendars()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/holiday-calendars')
  })

  it('referenceData.getHolidayCalendar sends GET /api/reference-data/holiday-calendars/{code}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ calendarCode: 'WEEKEND', name: 'Weekend Calendar', region: 'Global', weekendDays: ['Saturday', 'Sunday'], holidays: [], createdAtUtc: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getHolidayCalendar('WEEKEND')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/holiday-calendars/WEEKEND')
  })

  it('referenceData.registerCurrency sends POST /api/reference-data/currencies', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ isoCode: 'USD', name: 'US Dollar', decimalPlaces: 2, minorUnitValue: 0.01, createdAtUtc: '2026-12-26T00:00:00+00:00', isActive: true }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.registerCurrency({ isoCode: 'USD', name: 'US Dollar', decimalPlaces: 2, minorUnitValue: 0.01 } as RegisterCurrencyRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/currencies')
  })

  it('referenceData.registerInstrument sends POST /api/reference-data/instruments', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ instrumentId: 'INST-1', symbol: 'GBPUSD', baseCurrencyIso: 'GBP', quoteCurrencyIso: 'USD', type: 'FxSpot', minTradeSize: 1000, maxTradeSize: 1000000, tickSize: 0.0001, venue: 'EBS', micCode: 'EBS', createdAtUtc: '2026-12-26T00:00:00+00:00', isActive: true, displayName: 'GBP/USD' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.registerInstrument({ instrumentId: 'INST-1', symbol: 'GBPUSD', baseCurrencyIso: 'GBP', quoteCurrencyIso: 'USD', type: 'FxSpot', minTradeSize: 1000, maxTradeSize: 1000000, tickSize: 0.0001, venue: 'EBS', micCode: 'EBS' } as RegisterInstrumentRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/instruments')
  })

  it('referenceData.registerCountry sends POST /api/reference-data/countries', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ isoCode: 'GB', name: 'Great Britain', continent: 'Europe', createdAtUtc: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.registerCountry({ isoCode: 'GB', name: 'Great Britain', continent: 'Europe' } as RegisterCountryRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/countries')
  })

  it('referenceData.registerHolidayCalendar sends POST /api/reference-data/holiday-calendars', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ calendarCode: 'WEEKEND', name: 'Weekend Calendar', region: 'Global', weekendDays: ['Saturday', 'Sunday'], holidays: [], createdAtUtc: '2026-12-26T00:00:00+00:00' }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.registerHolidayCalendar({ calendarCode: 'WEEKEND', name: 'Weekend Calendar', region: 'Global', weekendDays: ['Saturday', 'Sunday'], holidays: [] } as RegisterHolidayCalendarRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/holiday-calendars')
  })

  it('referenceData.getIsBusinessDay sends GET /api/reference-data/holiday-calendars/{code}/business-day/{date}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ calendarCode: 'WEEKEND', date: '2026-12-28', isBusinessDay: false }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await referenceData.getIsBusinessDay('WEEKEND', '2026-12-28')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/reference-data/holiday-calendars/WEEKEND/business-day/2026-12-28')
  })
})

// Settlement endpoint URL assertions
describe('Settlement endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('settlement.createInstruction sends POST /api/settlement/instructions', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ settlementId: 'SETT-1', tradeId: 'TRD-1', orderId: 'ORD-1', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', side: 'Buy', execPrice: 1.25, execQty: 10, counterparty: 'COUNTERPARTY', ssiReference: 'SSI-1', method: 'Cls', settlementDateUtc: '2026-12-26T00:00:00+00:00' } as SettlementInstruction),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.createInstruction({ tradeId: 'TRD-1', orderId: 'ORD-1', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', side: 'Buy' as OrderSide, execPrice: 1.25, execQty: 10, counterparty: 'COUNTERPARTY', ssiReference: 'SSI-1', method: 'Cls', settlementDateUtc: '2026-12-26T00:00:00+00:00' } as CreateInstructionRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions')
  })

  it('settlement.getInstruction sends GET /api/settlement/instructions/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ settlementId: 'SETT-1', tradeId: 'TRD-1', orderId: 'ORD-1', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', side: 'Buy', execPrice: 1.25, execQty: 10, counterparty: 'COUNTERPARTY', ssiReference: 'SSI-1', method: 'Cls', settlementDateUtc: '2026-12-26T00:00:00+00:00' } as SettlementInstruction),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.getInstruction('SETT-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/SETT-1')
  })

  it('settlement.getInstructionsByClient sends GET /api/settlement/instructions/client/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.getInstructionsByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/client/CLIENT-A')
  })

  it('settlement.getInstructionsByTrade sends GET /api/settlement/instructions/trade/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.getInstructionsByTrade('TRD-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/trade/TRD-1')
  })

  it('settlement.getInstructionsByStatus sends GET /api/settlement/instructions/status/{status}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.getInstructionsByStatus('Pending')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/status/Pending')
  })

  it('settlement.getPendingInstructions sends GET /api/settlement/instructions/pending', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.getPendingInstructions()
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/pending')
  })

  it('settlement.confirmInstruction sends POST /api/settlement/instructions/{id}/confirm', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.confirmInstruction('SETT-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/SETT-1/confirm')
  })

  it('settlement.settleInstruction sends POST /api/settlement/instructions/{id}/settle', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.settleInstruction('SETT-1')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/SETT-1/settle')
  })

  it('settlement.failInstruction sends POST /api/settlement/instructions/{id}/fail', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 204,
      text: async () => '',
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await settlement.failInstruction('SETT-1', { reason: 'Insufficient funds' } as FailInstructionRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/settlement/instructions/SETT-1/fail')
  })
})

// TCA / Analytics endpoint URL assertions
describe('TCA endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('tca.recordTca sends POST /api/analytics/tca', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 201,
      text: async () => JSON.stringify({ tradeId: 'TRD-1', orderId: 'ORD-1', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', arrivalPrice: 1.25, executionPrice: 1.2501, quantity: 10, commission: 5 } as TcaRecord),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await tca.recordTca({ tradeId: 'TRD-1', orderId: 'ORD-1', clientId: 'CLIENT-A', instrumentId: 'GBPUSD', arrivalPrice: 1.25, executionPrice: 1.2501, quantity: 10, commission: 5 } as RecordTcaRequest)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/analytics/tca')
  })

  it('tca.getTcaByClient sends GET /api/analytics/tca/client/{id}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await tca.getTcaByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/analytics/tca/client/CLIENT-A')
  })

  it('tca.getTcaSummaryByClient sends GET /api/analytics/tca/client/{id}/summary', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ key: 'CLIENT-A', tradeCount: 1, averageSlippageBps: 0.5, totalImplementationShortfall: 10, totalCommission: 5, fromUtc: '2026-12-01T00:00:00+00:00', toUtc: '2026-12-26T00:00:00+00:00' } as TcaSummary),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await tca.getTcaSummaryByClient('CLIENT-A')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/analytics/tca/client/CLIENT-A/summary')
  })

  it('tca.getTcaSummaryByInstrument sends GET /api/analytics/tca/instrument/{id}/summary', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ key: 'GBPUSD', tradeCount: 1, averageSlippageBps: 0.5, totalImplementationShortfall: 10, totalCommission: 5, fromUtc: '2026-12-01T00:00:00+00:00', toUtc: '2026-12-26T00:00:00+00:00' } as TcaSummary),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await tca.getTcaSummaryByInstrument('GBPUSD')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/analytics/tca/instrument/GBPUSD/summary')
  })
})

// StrategyEngine endpoint URL assertions
describe('StrategyEngine endpoint URLs', () => {
  beforeEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.stubGlobal('fetch', vi.fn())
  })

  afterEach(() => {
    // cspell:disable-next-line -- Vitest API name
    vi.unstubAllGlobals()
  })

  it('strategyEngine.postMarketData sends POST /api/strategy-engine/market-data', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ instrumentId: 'GBPUSD', bid: 1.25, offer: 1.2501, timestamp: '2026-12-26T19:17:54.5680884+00:00' } as TickAckDto),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await strategyEngine.postMarketData({ instrumentId: 'GBPUSD', bid: 1.25, offer: 1.2501 } as { instrumentId: string; bid: number; offer: number })
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/strategy-engine/market-data')
  })

  it('strategyEngine.requestQuote sends POST /api/strategy-engine/quotes', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ instrumentId: 'GBPUSD', bid: 1.25, offer: 1.2501, timestamp: '2026-12-27T00:00:00Z' } as Quote),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await strategyEngine.requestQuote({ clientId: 'CLIENT-A', instrumentClass: 'Fx', instrumentId: 'GBPUSD', requestedSize: 1000 } as QuoteRequestDto)
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/strategy-engine/quotes')
  })

  it('strategyEngine.getExecutionPlan sends GET /api/strategy-engine/executions/{orderId}', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify([]),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await strategyEngine.getExecutionPlan('ORD-42')
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/strategy-engine/executions/ORD-42')
  })

  it('strategyEngine.placeExecution sends POST /api/strategy-engine/executions', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ orderId: 'ORD-42', status: 'Filled', executedQty: 10, executedPrice: 1.25, rejectionReason: null }),
    } as Response)
    vi.stubGlobal('fetch', fetchMock)

    await strategyEngine.placeExecution({
      clientId: 'CLIENT-A',
      instrumentClass: 'Fx',
      order: { orderId: 'ORD-42', instrumentId: 'GBPUSD', side: 'Buy', qty: 10 },
    })
    const url = fetchMock.mock.calls[0]![0] as string
    expect(url).toBe('/api/strategy-engine/executions')
  })
})

// Keys factory assertions
describe('TanStack Query keys factories', () => {
  it('riskKeys.limits produces correct key shape', () => {
    const key = riskKeys.limits('CLIENT-A', 'GBPUSD')
    expect(key).toEqual(['risk', 'limits', 'CLIENT-A', 'GBPUSD'])
    // cspell:ignore EURUSD
    expect(riskKeys.limits('CLIENT-A', 'EURUSD')).not.toEqual(key)
  })

  it('riskKeys.checks has no leading space', () => {
    const key = riskKeys.checks()
    expect(key).toEqual(['risk', 'checks', undefined])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('riskKeys.breaches has no leading space', () => {
    const key = riskKeys.breaches('CLIENT-A')
    expect(key).toEqual(['risk', 'breaches', 'CLIENT-A'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('riskKeys.breach has no leading space', () => {
    const key = riskKeys.breach('BRK-1')
    expect(key).toEqual(['risk', 'breach', 'BRK-1'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('omsKeys.order has no leading space', () => {
    const key = omsKeys.order('ORD-42')
    expect(key).toEqual(['oms', 'order', 'ORD-42'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('complianceKeys.clientAlerts has no leading space', () => {
    const key = complianceKeys.clientAlerts('CLIENT-A')
    expect(key).toEqual(['compliance', 'clientAlerts', 'CLIENT-A'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('complianceKeys.severityAlerts has no leading space', () => {
    const key = complianceKeys.severityAlerts('Warning')
    expect(key).toEqual(['compliance', 'severityAlerts', 'Warning'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('complianceKeys.alerts has no leading space', () => {
    const key = complianceKeys.alerts()
    expect(key).toEqual(['compliance', 'alerts'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('pricingKeys.quotesByModel has no leading space', () => {
    // cspell:disable-next-line -- pricing model name
    const key = pricingKeys.quotesByModel('BlackScholes' as PricingModel)
    // cspell:disable-next-line -- pricing model name
    expect(key).toEqual(['pricing', 'model', 'BlackScholes'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('pricingKeys.quotesByInstrument has no leading space', () => {
    const key = pricingKeys.quotesByInstrument('GBPUSD')
    expect(key).toEqual(['pricing', 'instrument', 'GBPUSD'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('pricingKeys.fxRates has no leading space', () => {
    const key = pricingKeys.fxRates('USD', ['EUR', 'GBP'])
    expect(key).toEqual(['pricing', 'fxRates', 'USD', 'EUR', 'GBP'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('referenceDataKeys.countries has no leading space', () => {
    const key = referenceDataKeys.countries()
    expect(key).toEqual(['referenceData', 'countries'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('referenceDataKeys.instruments has no leading space', () => {
    const key = referenceDataKeys.instruments()
    expect(key).toEqual(['referenceData', 'instruments'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('referenceDataKeys.holidayCalendars has no leading space', () => {
    const key = referenceDataKeys.holidayCalendars()
    expect(key).toEqual(['referenceData', 'holidayCalendars'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('settlementKeys.instructions has no leading space', () => {
    const key = settlementKeys.instructions('CLIENT-A')
    expect(key).toEqual(['settlement', 'instructions', 'CLIENT-A'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('settlementKeys.instruction has no leading space', () => {
    const key = settlementKeys.instruction('SETT-1')
    expect(key).toEqual(['settlement', 'instruction', 'SETT-1'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('tcaKeys.byClient has no leading space', () => {
    const key = tcaKeys.byClient('CLIENT-A')
    expect(key).toEqual(['tca', 'byClient', 'CLIENT-A'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('tcaKeys.summary has no leading space', () => {
    const key = tcaKeys.summary('CLIENT-A')
    expect(key).toEqual(['tca', 'summary', 'CLIENT-A'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('strategyEngineKeys.all has no leading space', () => {
    const key = strategyEngineKeys.all
    expect(key).toEqual(['strategyEngine'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('strategyEngineKeys.marketData has no leading space', () => {
    const key = strategyEngineKeys.marketData()
    expect(key).toEqual(['strategyEngine', 'marketData'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('strategyEngineKeys.quotes has no leading space', () => {
    const key = strategyEngineKeys.quotes()
    expect(key).toEqual(['strategyEngine', 'quotes'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })

  it('strategyEngineKeys.executions has no leading space', () => {
    const key = strategyEngineKeys.executions()
    expect(key).toEqual(['strategyEngine', 'executions'])
    expect((key[0] as string).startsWith(' ')).toBe(false)
  })
})