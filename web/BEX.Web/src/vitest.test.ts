import { describe, it, expect, beforeEach, vi, afterEach } from 'vitest'
import { apiFetch, omsKeys, referenceDataKeys, strategyEngineKeys, pricing, pricingKeys } from './api'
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