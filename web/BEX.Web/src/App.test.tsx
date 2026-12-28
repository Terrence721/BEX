// cspell:ignore EURUSD GBPUSD
// Component tests for the BEX Workbench shell (App.tsx).
//
// The api module is factory-mocked so no screen or mutation touches the network.
// The real module is spread in first (importOriginal) so the query-key factories
// keep their real shapes — a mutation invalidating a different key than the one
// its query registered under is the silent bug the shape-preserving mocks catch.
// `useBackendOnline` probes global `fetch` directly, so that is stubbed per test.
// App owns a module-level QueryClient, so every test re-imports the App module
// (vi.resetModules + dynamic import) to get a fresh cache.

import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'

vi.mock('./api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./api')>()
  return {
    ...actual,
    oms: {
      submitOrder: vi.fn(),
      cancelOrder: vi.fn(),
      replaceOrder: vi.fn(),
      getOrder: vi.fn(),
      getClientOrders: vi.fn(),
      getClientOpenOrders: vi.fn(),
      onboardClient: vi.fn(),
      updateClient: vi.fn(),
      getClientsByType: vi.fn(),
      getOrderExecutions: vi.fn(),
      getLatestExecution: vi.fn(),
    },
    risk: {
      checkRisk: vi.fn(),
      getChecksByOrder: vi.fn(),
      getChecksByClient: vi.fn(),
      getChecksByStatus: vi.fn(),
      getClientLimits: vi.fn(),
      setRiskLimit: vi.fn(),
      removeRiskLimit: vi.fn(),
      calculateCapital: vi.fn(),
      getUnacknowledgedBreaches: vi.fn(),
      getBreachesByClient: vi.fn(),
      getBreachesBySeverity: vi.fn(),
      acknowledgeBreach: vi.fn(),
    },
    compliance: {
      recordAlert: vi.fn(),
      getUnacknowledgedAlerts: vi.fn(),
      getAlertsByClient: vi.fn(),
      getAlertsBySeverity: vi.fn(),
      getAlertsByCheckType: vi.fn(),
      acknowledgeAlert: vi.fn(),
    },
    pricing: {
      computeQuote: vi.fn(),
      getQuote: vi.fn(),
      getQuotesByInstrument: vi.fn(),
      getLatestQuoteByInstrument: vi.fn(),
      getQuotesByModel: vi.fn(),
      deleteQuote: vi.fn(),
      getFxRates: vi.fn(),
    },
    referenceData: {
      getCurrencies: vi.fn(),
      getCurrency: vi.fn(),
      registerCurrency: vi.fn(),
      getInstruments: vi.fn(),
      getInstrument: vi.fn(),
      getInstrumentBySymbol: vi.fn(),
      registerInstrument: vi.fn(),
      getCountries: vi.fn(),
      getCountry: vi.fn(),
      registerCountry: vi.fn(),
      getHolidayCalendars: vi.fn(),
      getHolidayCalendar: vi.fn(),
      getIsBusinessDay: vi.fn(),
      registerHolidayCalendar: vi.fn(),
    },
    settlement: {
      createInstruction: vi.fn(),
      getInstruction: vi.fn(),
      getInstructionsByClient: vi.fn(),
      getInstructionsByTrade: vi.fn(),
      getInstructionsByStatus: vi.fn(),
      getPendingInstructions: vi.fn(),
      confirmInstruction: vi.fn(),
      settleInstruction: vi.fn(),
      failInstruction: vi.fn(),
    },
    tca: {
      recordTca: vi.fn(),
      getTcaByClient: vi.fn(),
      getTcaSummaryByClient: vi.fn(),
      getTcaSummaryByInstrument: vi.fn(),
    },
    strategyEngine: {
      postMarketData: vi.fn(),
      requestQuote: vi.fn(),
      placeExecution: vi.fn(),
      getExecutionPlan: vi.fn(),
    }
    // No per-object `as typeof actual.oms` casts: those re-typed each vi.fn()
    // back to the plain api signature and hid `.mockResolvedValue` & friends.
    // Cast the whole object once instead, so the vi.fn()s stay mock-typed and
    // `vi.mocked(api, { deep: true })` maps them to MockedFunctionDeep.
  } as typeof actual
})

/**
 * Fresh App module (fresh QueryClient) plus the freshly-mocked api module, so
 * tests seed data the same instance App's screens and mutations will call.
 *
 * `api` is imported before `App`: with vi.resetModules the registry is empty, so
 * importing `./api` first registers the mock; App's static `import './api'`
 * then resolves to that same registered instance. A parallel import would race
 * the registry and could hand App a different instance than the test holds.
 *
 * The `seed` callback runs *before* `render`, so any mount-time query (OMS is
 * the default tab; each screen's queries fire as it mounts) sees its data —
 * seeding after the first await is too late for a query that already fired.
 */
type MockedApi = ReturnType<typeof deepMockApi>

function deepMockApi(module: typeof import('./api')) {
  return vi.mocked(module, { deep: true })
}

async function mountWorkbench(seed?: (api: MockedApi) => void) {
  vi.resetModules()
  const apiModule = await import('./api')
  const api = deepMockApi(apiModule)
  seed?.(api)
  const appModule = await import('./App')
  render(<appModule.default />)
  return { api, user: userEvent.setup() }
}

beforeEach(() => {
  // The backend-health probe defaults to "online" unless a test points the stub
  // at a failed response.
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true, status: 200 } as unknown as Response))
})

afterEach(() => {
  // cspell:disable-next-line -- Vitest API name
  vi.unstubAllGlobals()
})

describe('BEX Workbench (App)', () => {
  it('opens on the OMS screen and shows the empty state when the client has no orders', async () => {
    const { api } = await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([])
    })

    expect(await screen.findByText('No orders found.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Order Management' })).toBeInTheDocument()
    expect(api.oms.getClientOrders).toHaveBeenCalledWith('client-1')
    expect(screen.queryByText(/Backend reconnecting/)).toBeNull()
  })

  it('renders the order table when orders exist', async () => {
    // OMS is the default tab: its order query fires at mount, so seed pre-render.
    await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([
        {
          orderId: 'ord-1001', clientId: 'client-1', instrumentId: 'EURUSD',
          side: 'Buy', qty: 500, type: 'Market', timeInForce: 'Day',
          status: 'Working', createdAt: '2026-12-28T09:00:00Z',
        },
      ])
    })

    expect(await screen.findByText('ord-1001')).toBeInTheDocument()
    expect(screen.getByText('Working')).toBeInTheDocument()
  })

  it('onboards a client from the OMS screen', async () => {
    const { api, user } = await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([])
      a.oms.onboardClient.mockResolvedValue({
        clientId: 'client-99', name: 'Client 99', type: 'Retail', isActive: true,
      })
    })

    await user.click(screen.getByRole('button', { name: 'Onboard Client' }))

    expect(await screen.findByText(/Onboarded client-99 \(Retail\)/)).toBeInTheDocument()
    expect(api.oms.onboardClient).toHaveBeenCalledWith(
      expect.objectContaining({ type: 'Retail', name: expect.anything(), clientId: expect.anything() }),
    )
  })

  it('switches between all eight context screens', async () => {
    const { user } = await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([])
    })

    // OMS last, so the final assertions are about returning to the default tab.
    const tabs: Array<[button: string, heading: string]> = [
      ['Risk', 'Risk Monitor'],
      ['Compliance', 'Compliance Surveillance'],
      ['Pricing', 'Pricing Quote'],
      ['Reference Data', 'Reference Data'],
      ['Settlement', 'Settlement Instructions'],
      ['TCA', 'TCA Monitor'],
      ['StrategyEngine', 'StrategyEngine'],
      ['OMS', 'Order Management'],
    ]
    for (const [button, heading] of tabs) {
      await user.click(screen.getByRole('button', { name: button }))
      expect(await screen.findByRole('heading', { name: heading })).toBeInTheDocument()
    }

    // Leaving a screen unmounts it — only one pane is rendered at a time.
    expect(screen.queryByRole('heading', { name: 'Order Management' })).not.toBeNull()
    expect(screen.queryByRole('heading', { name: 'Risk Monitor' })).toBeNull()
  })

  it('shows the reconnect banner when the backend probe reports the API down', async () => {
    // Stub fetch before mount: useBackendOnline probes immediately on mount, so
    // a probe that resolves "online" would already have run before the test
    // could re-stub, and only the 3s interval tick would ever flip it.
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false, status: 502 } as unknown as Response))
    await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([])
    })

    // role="status" is a live region: its accessible name is not computed from
    // the banner's text, so match on role alone and assert the text separately.
    const banner = await screen.findByRole('status')
    expect(banner).toHaveTextContent(/Backend reconnecting/)
  })

  it('shows the reconnect banner when the backend probe hits a network error', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('network unreachable')))
    await mountWorkbench((a) => {
      a.oms.getClientOrders.mockResolvedValue([])
    })

    const banner = await screen.findByRole('status')
    expect(banner).toHaveTextContent(/Backend reconnecting/)
  })

  it('acknowledges a compliance alert from the Compliance screen', async () => {
    const { api, user } = await mountWorkbench()
    api.compliance.getUnacknowledgedAlerts.mockResolvedValue([
      {
        alertId: 'alert-9', orderId: 'ord-2001', clientId: 'client-1', instrumentId: 'EURUSD',
        ruleId: 'RULE-1', checkType: 'MaxOrderSize', severity: 'Critical', reason: 'over limit',
        limitValue: 1000, actualValue: 1500, detectedAtUtc: '2026-12-28T09:00:00Z',
        detectedAt: '2026-12-28T09:00:00Z', isAcknowledged: false,
      },
    ])
    api.compliance.acknowledgeAlert.mockResolvedValue(undefined)

    await user.click(screen.getByRole('button', { name: 'Compliance' }))
    expect(await screen.findByText('alert-9')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Ack' }))
    expect(api.compliance.acknowledgeAlert).toHaveBeenCalledWith('alert-9')
  })

  it('surfaces live-rate failures as an alert on the Pricing screen', async () => {
    const { api, user } = await mountWorkbench()
    api.pricing.getQuotesByModel.mockResolvedValue([])
    api.pricing.getFxRates.mockRejectedValue(new Error('upstream down'))

    await user.click(screen.getByRole('button', { name: 'Pricing' }))
    // role="alert" is a live region too — assert the text, not the name option.
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Live rates unavailable: upstream down')
  })

  it('loads the execution plan and records a placed execution on the StrategyEngine screen', async () => {
    const { api, user } = await mountWorkbench()
    api.strategyEngine.getExecutionPlan.mockResolvedValue({
      orderId: 'ord-001', status: 'PartiallyFilled', executedQty: 100,
      executedPrice: 1.25, rejectionReason: null,
    })
    api.strategyEngine.placeExecution.mockResolvedValue({
      orderId: 'ord-777', status: 'Filled', executedQty: 250,
      executedPrice: 1.2501, rejectionReason: null,
    })

    await user.click(screen.getByRole('button', { name: 'StrategyEngine' }))
    expect(await screen.findByText('PartiallyFilled')).toBeInTheDocument()

    // Defaults in the Execution form: ClientId client-1, class Futures,
    // instrument GBPUSD, side Buy, qty 250 — the button builds its own orderId.
    await user.click(screen.getByRole('button', { name: 'Place Execution' }))
    expect(await screen.findByText(/Executed 250 @ 1\.2501 \(Filled\)/)).toBeInTheDocument()
    expect(api.strategyEngine.placeExecution).toHaveBeenCalledWith({
      clientId: 'client-1',
      instrumentClass: 'Futures',
      order: {
        orderId: expect.stringMatching(/^ord-\d+$/),
        instrumentId: 'GBPUSD',
        side: 'Buy',
        qty: 250,
      },
    })
  })
})
