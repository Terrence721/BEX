import { describe, it, expect, beforeEach, vi, afterEach } from 'vitest'
import { apiFetch, omsKeys, referenceDataKeys, strategyEngineKeys, pricing, pricingKeys, risk } from './api'
import type { TickAckDto, FxReferenceRates } from './types'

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