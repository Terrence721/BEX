// cspell:ignore EURUSD BlackScholes
// BEX Workbench — Phase 9 React + TanStack Query shell
// Navigates all 8 bounded contexts via /api proxies to Aspire services.

import { useState, useEffect } from 'react'
import {
  QueryClient, QueryClientProvider,
  useQuery, useMutation,
} from '@tanstack/react-query'
import type { OrderSide } from './api'
import {
  oms,
  risk,
  compliance,
  pricing,
  referenceData,
  settlement,
  tca,
  strategyEngine,
  // Query keys live with the API client so the cache key a query registers under
  // is the same literal its mutation invalidates. Duplicated key objects here are
  // what let 'Load Currencies' and the OMS refresh buttons silently no-op.
  omsKeys,
  riskKeys,
  complianceKeys,
  pricingKeys,
  referenceDataKeys as refDataKeys,
  settlementKeys,
  tcaKeys,
  strategyEngineKeys,
} from './api'

// ---- TanStack Query client ----
const queryClient = new QueryClient()

// ---- OMS useQueries ----
function useOmsOrders(clientId?: string) {
  return useQuery({
    queryKey: omsKeys.orders(clientId),
    queryFn: () => oms.getClientOrders(clientId ?? 'client-1'),
    staleTime: 30_000,
  })
}


// ---- Risk useQueries ----
function useRiskBreaches(clientId?: string) {
  return useQuery({
    queryKey: riskKeys.breaches(clientId),
    queryFn: () => risk.getBreachesByClient(clientId ?? 'client-1'),
    staleTime: 30_000,
  })
}

function useRiskChecksByOrder(orderId: string) {
  return useQuery({
    queryKey: riskKeys.checks(orderId),
    queryFn: () => risk.getChecksByOrder(orderId),
    staleTime: 30_000,
  })
}

function useRiskLimits(clientId?: string, instrumentId?: string) {
  return useQuery({
    queryKey: riskKeys.limits(clientId, instrumentId),
    queryFn: () => risk.getClientLimits(clientId ?? 'client-1', instrumentId),
    staleTime: 30_000,
  })
}

// ---- Compliance useQueries ----
function useComplianceAlerts() {
  return useQuery({
    queryKey: complianceKeys.alerts(),
    queryFn: () => compliance.getUnacknowledgedAlerts(),
    staleTime: 30_000,
  })
}


// ---- Pricing useQueries ----
function useQuotesByModel(model: string) {
  return useQuery({
    queryKey: pricingKeys.quotesByModel(model as any),
    queryFn: () => pricing.getQuotesByModel(model as any),
    staleTime: 30_000,
  })
}

// Live base-rate ticker: the Frankfurter/ECB daily fixing. Cheap + cached
// server-side, so a 30s poll is fine; refetchOnWindowFocus keeps it fresh.
function useFxRates(baseCurrency: string, quoteCurrencies: string[]) {
  return useQuery({
    queryKey: pricingKeys.fxRates(baseCurrency, quoteCurrencies),
    queryFn: () => pricing.getFxRates(baseCurrency, quoteCurrencies),
    refetchInterval: 30_000,
    retry: 1,
  })
}

// ---- ReferenceData useQueries ----
function useCurrencies() {
  return useQuery({
    queryKey: refDataKeys.currencies(),
    queryFn: () => referenceData.getCurrencies(),
    staleTime: 60_000,
  })
}

// ---- Settlement useQueries ----
function useSettlementInstructions(clientId?: string) {
  return useQuery({
    queryKey: settlementKeys.instructions(clientId),
    queryFn: () => settlement.getInstructionsByClient(clientId ?? 'client-1'),
    staleTime: 30_000,
  })
}

// ---- TCA useQueries ----
function useTcaByClient(clientId: string) {
  return useQuery({
    queryKey: tcaKeys.byClient(clientId),
    queryFn: () => tca.getTcaByClient(clientId),
    staleTime: 30_000,
  })
}

// ---- StrategyEngine useQueries ----
function useExecutionPlan(orderId: string) {
  return useQuery({
    queryKey: strategyEngineKeys.executions(),
    queryFn: () => strategyEngine.getExecutionPlan(orderId),
    staleTime: 30_000,
  })
}

// ---- StrategyEngine mutations ----
function usePostMarketDataMutation() {
  return useMutation({
    mutationFn: (tick: Parameters<typeof strategyEngine.postMarketData>[0]) => strategyEngine.postMarketData(tick),
    onSuccess: () => {
      // a fresh tick changes the price the plan is executed at, so re-render the plan
      queryClient.invalidateQueries({ queryKey: strategyEngineKeys.executions() })
    },
  })
}

function useRequestQuoteMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof strategyEngine.requestQuote>[0]) => strategyEngine.requestQuote(body),
  })
}

function usePlaceExecutionMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof strategyEngine.placeExecution>[0]) => strategyEngine.placeExecution(body),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: strategyEngineKeys.executions() })
    },
  })
}

// ---- OMS mutations ----
function useSubmitOrderMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof oms.submitOrder>[0]) => oms.submitOrder(body),
    onSuccess: () => {
      // refetch queries
      queryClient.invalidateQueries({ queryKey: omsKeys.orders() })
    },
  })
}

function useOnboardClientMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof oms.onboardClient>[0]) => oms.onboardClient(body),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: omsKeys.orders() })
    },
  })
}

function useUpdateClientMutation() {
  return useMutation({
    mutationFn: (args: { clientId: string; body: Parameters<typeof oms.updateClient>[1] }) => {
      return oms.updateClient(args.clientId, args.body)
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: omsKeys.orders() })
    },
  })
}

// ---- Risk mutations ----




// ---- Compliance mutations ----

function useAcknowledgeAlertMutation() {
  return useMutation({
    mutationFn: (alertId: string) => compliance.acknowledgeAlert(alertId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: complianceKeys.alerts() })
    },
  })
}

// ---- Pricing mutations ----
function useComputeQuoteMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof pricing.computeQuote>[0]) => pricing.computeQuote(body),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: pricingKeys.all })
    },
  })
}

// ---- Settlement mutations ----
function useCreateInstructionMutation() {
  return useMutation({
    mutationFn: (body: Parameters<typeof settlement.createInstruction>[0]) =>
      settlement.createInstruction(body),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: settlementKeys.instructions() })
    },
  })
}

// ---- TCA mutations ----

// ---- StrategyEngine mutations ----



// ---- Register mutations (ReferenceData) ----



// ---- Component screens ----

function OmsScreen() {
  const { data: orders, isLoading: omsLoading, refetch } = useOmsOrders()
  const { mutate: submit, isPending: submitPending } = useSubmitOrderMutation()
  const { mutate: update, isPending: updatePending } = useUpdateClientMutation()
  const { mutate: onboard, isPending: onboardPending, error: onboardError, data: onboarded } = useOnboardClientMutation()

  return (
    <section aria-label="OMS">
      <h2>Order Management</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Orders</button>
        <button
          onClick={() => {
            // Timestamp id: guaranteed fresh against the OMS singleton client store
            // (which already holds ids from prior clicks/process), so every click
            // 201s. The button is disabled while the request is in flight, so two
            // clicks can't share a millisecond.
            const n = Date.now()
            onboard({ clientId: `client-${n}`, name: `Client ${n}`, type: 'Retail' })
          }}
          disabled={onboardPending}
        >
          Onboard Client
        </button>
        <button
          onClick={() => update({
            clientId: 'client-1',
            body: { name: 'Client 1', type: 'Institutional' },
          })}
          disabled={updatePending}
        >
          Update Client
        </button>
      </div>
      {onboardError && (
        <p className="feedback-error" role="alert">
          {onboardError.message}
        </p>
      )}
      {onboarded && !onboardError && (
        <p className="feedback-good">
          Onboarded {onboarded.clientId} ({onboarded.type}).
        </p>
      )}
      {omsLoading && <p>Loading orders…</p>}
      {orders && orders.length > 0 ? (
        <table>
          <thead>
            <tr><th>OrderId</th><th>ClientId</th><th>Side</th><th>Instrument</th><th>Qty</th><th>Status</th><th>CreatedAt</th></tr>
          </thead>
          <tbody>
            {orders.map((o) => (
              <tr key={o.orderId}>
                <td>{o.orderId}</td>
                <td>{o.clientId}</td>
                <td>{o.side}</td>
                <td>{o.instrumentId}</td>
                <td>{o.qty}</td>
                <td>{o.status}</td>
                <td>{o.createdAt}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No orders found.</p>}
      <hr />
      <h3>Submit Order</h3>
      <div className="controls">
        <label>ClientId <input defaultValue="client-1" /></label>
        <label>OrderId <input defaultValue="ord-001" /></label>
        <label>Side <select>
          <option value="Buy">Buy</option>
          <option value="Sell">Sell</option>
        </select></label>
        <label>Instrument <input defaultValue="EURUSD" /></label>
        <label>Qty <input defaultValue="1000" /></label>
        <label>Type <select>
          <option value="Market">Market</option>
          <option value="Limit">Limit</option>
        </select></label>
        <label>TimeInForce <select>
          <option value="Day">Day</option>
          <option value="GTC">GTC</option>
          <option value="IOC">IOC</option>
          <option value="FOK">FOK</option>
        </select></label>
        <button onClick={() => submit({ orderId: `ord-${Date.now()}`, clientId: 'client-1', instrumentId: 'EURUSD', side: 'Buy', qty: 1000, type: 'Market', timeInForce: 'Day' })} disabled={submitPending}>
          Submit
        </button>
      </div>
    </section>
  )
}

function RiskScreen() {
  const { data: breaches, isLoading: riskLoading, refetch } = useRiskBreaches()
  const { data: checks } = useRiskChecksByOrder('ord-2001')
  const { data: limits } = useRiskLimits()

  return (
    <section aria-label="Risk">
      <h2>Risk Monitor</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Breaches</button>
      </div>
      {riskLoading && <p>Loading breaches…</p>}
      {breaches && breaches.length > 0 ? (
        <table>
          <thead>
            <tr><th>BreachId</th><th>Severity</th><th>Instrument</th><th>Check</th><th>Reason</th><th>LimitValue</th><th>ActualValue</th></tr>
          </thead>
          <tbody>
            {breaches.map((b) => (
              <tr key={b.breachId}>
                <td>{b.breachId}</td>
                <td>{b.severity}</td>
                <td>{b.instrumentId}</td>
                <td>{b.checkType}</td>
                <td>{b.reason}</td>
                <td>{b.limitValue}</td>
                <td>{b.actualValue}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No unacknowledged breaches.</p>}
      {checks && checks.length > 0 && (
        <>
          <h3>Checks by Order ord-2001</h3>
          <table>
          <thead><tr><th>CheckId</th><th>Instrument</th><th>Status</th><th>BreachReason</th></tr></thead>
          <tbody>
            {checks.map((c) => (
              <tr key={c.checkId}>
                <td>{c.checkId}</td>
                <td>{c.instrumentId}</td>
                <td>{c.status}</td>
                <td>{c.breachReason}</td>
              </tr>
            ))}
          </tbody>
        </table>
        </>
      )}
      {limits && limits.length > 0 && (
        <>
          <h3>Client Limits</h3>
          <table>
          <thead><tr><th>LimitId</th><th>Instrument</th><th>LimitType</th><th>LimitValue</th><th>IsActive</th></tr></thead>
          <tbody>
            {limits.map((l) => (
              <tr key={l.limitId}>
                <td>{l.limitId}</td>
                <td>{l.instrumentId}</td>
                <td>{l.limitType}</td>
                <td>{l.limitValue}</td>
                <td>{l.isActive}</td>
              </tr>
            ))}
          </tbody>
        </table>
        </>
      )}
    </section>
  )
}

function ComplianceScreen() {
  const { data: alerts, isLoading: complianceLoading, refetch } = useComplianceAlerts()
  const { mutate: acknowledge, isPending: acknowledgePending } = useAcknowledgeAlertMutation()

  return (
    <section aria-label="Compliance">
      <h2>Compliance Surveillance</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Alerts</button>
      </div>
      {complianceLoading && <p>Loading alerts…</p>}
      {alerts && alerts.length > 0 ? (
        <table>
          <thead>
            <tr><th>AlertId</th><th>Severity</th><th>Instrument</th><th>CheckType</th><th>Reason</th><th>DetectedAt</th><th>Ack</th></tr>
          </thead>
          <tbody>
            {alerts.map((a) => (
              <tr key={a.alertId}>
                <td>{a.alertId}</td>
                <td>{a.severity}</td>
                <td>{a.instrumentId}</td>
                <td>{a.checkType}</td>
                <td>{a.reason}</td>
                <td>{a.detectedAt}</td>
                <td>
                  <button
                    disabled={acknowledgePending}
                    onClick={() => acknowledge(a.alertId)}
                  >
                    Ack
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No unacknowledged alerts.</p>}
    </section>
  )
}

function PricingScreen() {
  const { data: quotes, isLoading: pricingLoading, refetch } = useQuotesByModel('BlackScholes')
  const { mutate: computeQuoteMutation } = useComputeQuoteMutation()
  const {
    data: fxRates,
    isLoading: fxLoading,
    error: fxError,
    refetch: refetchFxRates,
  } = useFxRates('USD', ['EUR', 'GBP', 'JPY', 'CHF'])

  return (
    <section aria-label="Pricing">
      <h2>Pricing Quote</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Quotes</button>
      </div>
      {pricingLoading && <p>Loading quotes…</p>}
      {quotes && quotes.length > 0 ? (
        <table>
          <thead>
            <tr><th>QuoteId</th><th>Instrument</th><th>Bid</th><th>Ask</th><th>Mid</th><th>Model</th><th>QuotedAt</th></tr>
          </thead>
          <tbody>
            {quotes.map((q) => (
              <tr key={q.quoteId}>
                <td>{q.quoteId}</td>
                <td>{q.instrumentId}</td>
                <td>{q.bidPrice}</td>
                <td>{q.askPrice}</td>
                <td>{q.midPrice}</td>
                <td>{q.model}</td>
                <td>{q.quotedAt}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No quotes found.</p>}
      <hr />
      <h3>Compute Quote</h3>
      <div className="controls">
        <label>Instrument <input defaultValue="EURUSD" /></label>
        <label>Spot <input defaultValue="1.08" /></label>
        <label>Strike <input defaultValue="1.1" /></label>
        <label>Vol <input defaultValue="0.2" /></label>
        <label>Rate <input defaultValue="0.05" /></label>
        <label>TimeToExpiry <input defaultValue="30" /></label>
        <label>Model <select>
          <option value="BlackScholes">BlackScholes</option>
          <option value="Binomial">Binomial</option>
          <option value="MonteCarlo">MonteCarlo</option>
        </select></label>
        <button onClick={() => computeQuoteMutation({ instrumentId: 'EURUSD', spotPrice: 1.08, strikePrice: 1.1, volatility: 0.2, riskFreeRate: 0.05, timeToExpiry: 30, model: 'BlackScholes' })}>Compute</button>
      </div>
      <hr />
      <h3>Live Base Rates</h3>
      <p className="muted">No-key Frankfurter / ECB daily fixing — auto-refreshes every 30s.</p>
      <div className="controls">
        <button onClick={() => refetchFxRates()}>Refresh</button>
      </div>
      {fxLoading && <p>Loading live rates…</p>}
      {fxError && <p className="feedback-error" role="alert">Live rates unavailable: {String(fxError.message)}</p>}
      {fxRates && (
        <>
          <p className="feedback-good" role="status">
            {fxRates.baseCurrency} reference · {fxRates.rateDate} · fetched {new Date(fxRates.fetchedAtUtc).toLocaleTimeString()}
          </p>
          <table>
            <thead>
              <tr><th>Pair</th><th>Rate</th></tr>
            </thead>
            <tbody>
              {Object.entries(fxRates.rates).map(([code, rate]) => (
                <tr key={code}>
                  <td>{fxRates.baseCurrency}{code}</td>
                  <td>{rate}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </section>
  )
}

function ReferenceDataScreen() {
  const { data: currencies, isLoading: refDataLoading, isRefetching, refetch } = useCurrencies()

  return (
    <section aria-label="Reference Data">
      <h2>Reference Data</h2>
      <div className="controls">
        <button onClick={() => refetch()} disabled={isRefetching}>
          {isRefetching ? 'Refreshing…' : 'Load Currencies'}
        </button>
      </div>
      {refDataLoading && <p>Loading…</p>}
      {currencies && currencies.length > 0 ? (
        <table>
          <thead><tr><th>ISO</th><th>Name</th><th>DecimalPlaces</th><th>MinorUnitValue</th><th>IsActive</th></tr></thead>
          <tbody>
            {currencies.map((c) => (
              <tr key={c.isoCode}>
                <td>{c.isoCode}</td>
                <td>{c.name}</td>
                <td>{c.decimalPlaces}</td>
                <td>{c.minorUnitValue}</td>
                <td>{c.isActive}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No currencies loaded.</p>}
      {!refDataLoading && !isRefetching && currencies && currencies.length > 0 && (
        <p className="feedback-good" role="status">{currencies.length} currencies loaded.</p>
      )}
    </section>
  )
}

function SettlementScreen() {
  const { data: instructions, isLoading: settlementLoading, refetch } = useSettlementInstructions()
  const { mutate: create, isPending: createPending } = useCreateInstructionMutation()

  return (
    <section aria-label="Settlement">
      <h2>Settlement Instructions</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Instructions</button>
      </div>
      {settlementLoading && <p>Loading…</p>}
      {instructions && instructions.length > 0 ? (
        <table>
          <thead>
            <tr><th>SettlementId</th><th>TradeId</th><th>OrderId</th><th>ClientId</th><th>Instrument</th><th>Side</th><th>ExecPrice</th><th>ExecQty</th><th>Counterparty</th><th>Method</th><th>Status</th></tr>
          </thead>
          <tbody>
            {instructions.map((i) => (
              <tr key={i.settlementId}>
                <td>{i.settlementId}</td>
                <td>{i.tradeId}</td>
                <td>{i.orderId}</td>
                <td>{i.clientId}</td>
                <td>{i.instrumentId}</td>
                <td>{i.side}</td>
                <td>{i.execPrice}</td>
                <td>{i.execQty}</td>
                <td>{i.counterparty}</td>
                <td>{i.method}</td>
                <td>{i.status}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No instructions found.</p>}
      <hr />
      <h3>Create Instruction</h3>
      <div className="controls">
        <label>TradeId <input defaultValue="trade-001" /></label>
        <label>OrderId <input defaultValue="ord-001" /></label>
        <label>ClientId <input defaultValue="client-1" /></label>
        <label>Instrument <input defaultValue="EURUSD" /></label>
        <label>Side <select>
          <option value="Buy">Buy</option>
          <option value="Sell">Sell</option>
        </select></label>
        <label>ExecPrice <input defaultValue="1.08" /></label>
        <label>ExecQty <input defaultValue="1000" /></label>
        <label>Counterparty <input defaultValue="CounterpartyA" /></label>
        <label>Method <select>
          <option value="Cls">Cls</option>
          <option value="Correspondent">Correspondent</option>
          <option value="Bilateral">Bilateral</option>
        </select></label>
        <button onClick={() => create({
          tradeId: 'trade-001',
          orderId: 'ord-001',
          clientId: 'client-1',
          instrumentId: 'EURUSD',
          side: 'Buy',
          execPrice: 1.08,
          execQty: 1000,
          counterparty: 'CounterpartyA',
          method: 'Cls',
          ssiReference: '',
        })} disabled={createPending}>
          Create
        </button>
      </div>
    </section>
  )
}

function TcaScreen() {
  const { data: tcaRecords, isLoading: tcaLoading, refetch } = useTcaByClient('client-1')

  return (
    <section aria-label="TCA">
      <h2>TCA Monitor</h2>
      <div className="controls">
        <button onClick={() => refetch()}>Refresh Records</button>
      </div>
      {tcaLoading && <p>Loading…</p>}
      {tcaRecords && tcaRecords.length > 0 ? (
        <table>
          <thead>
            <tr><th>TradeId</th><th>OrderId</th><th>Instrument</th><th>Arrival</th><th>Exec</th><th>Slippage (bps)</th><th>Shortfall</th><th>Commission</th></tr>
          </thead>
          <tbody>
            {tcaRecords.map((r) => (
              <tr key={r.tradeId}>
                <td>{r.tradeId}</td>
                <td>{r.orderId}</td>
                <td>{r.instrumentId}</td>
                <td>{r.arrivalPrice.toFixed(4)}</td>
                <td>{r.executionPrice.toFixed(4)}</td>
                <td>{r.slippageBps.toFixed(2)}</td>
                <td>{r.implementationShortfall.toFixed(2)}</td>
                <td>{r.commission.toFixed(2)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p>No TCA records.</p>}
    </section>
  )
}

function StrategyScreen() {
  const { data: plan, isLoading: strategyLoading } = useExecutionPlan('ord-001')
  const { mutate: postMarketData, isPending: posting, data: ack, error: marketDataError } = usePostMarketDataMutation()
  const { mutate: requestQuote, isPending: quoting, data: quote, error: quoteError } = useRequestQuoteMutation()
  const { mutate: placeExecution, isPending: placing, data: executionPlan, error: executionError } = usePlaceExecutionMutation()

  return (
    <section aria-label="StrategyEngine">
      <h2>StrategyEngine</h2>
      {/* Market-data feed: post a tick into the price provider. The default bid/offer is well
          off the seeded 1.2345/1.2346 so the invalidated plan visibly re-prices. */}
      <h3>Market Data</h3>
      <div className="controls">
        {/* cspell:ignore GBPUSD */}
        <label>Instrument <input defaultValue="GBPUSD" /></label>
        <label>Bid <input defaultValue="1.2500" /></label>
        <label>Offer <input defaultValue="1.2501" /></label>
        <button
          onClick={(e) => {
            const row = e.currentTarget.parentElement!
            const instrument = (row.querySelector('input')!.value) || 'GBPUSD'
            const bid = Number((row.querySelectorAll('input')[1] as HTMLInputElement).value) || 0
            const offer = Number((row.querySelectorAll('input')[2] as HTMLInputElement).value) || 0
            postMarketData({ instrumentId: instrument, bid, offer })
          }}
          disabled={posting}
        >
          Post Market Data
        </button>
      </div>
      {marketDataError && <p className="feedback-error" role="alert">{marketDataError.message}</p>}
      {ack && !marketDataError && (
        <p className="feedback-good">
          Posted tick for {ack.instrumentId} @ {ack.bid}/{ack.offer}.
        </p>
      )}

      <h3>Quote</h3>
      <div className="controls">
        {/* cspell:ignore GBPUSD */}
        <label>ClientId <input defaultValue="client-1" /></label>
        <label>Instrument Class <select defaultValue="Spot"><option value="Spot">Spot</option><option value="Futures">Futures</option></select></label>
        <label>Instrument <input defaultValue="GBPUSD" /></label>
        <label>Requested Size <input defaultValue="100000" /></label>
        <button
          onClick={(e) => {
            const row = e.currentTarget.parentElement!
            const inputs = row.querySelectorAll('input')
            const select = row.querySelector('select') as HTMLSelectElement
            requestQuote({
              clientId: inputs[0].value || 'client-1',
              instrumentClass: select.value,
              instrumentId: inputs[1].value || 'GBPUSD',
              requestedSize: Number(inputs[2].value) || 0,
            })
          }}
          disabled={quoting}
        >
          Request Quote
        </button>
      </div>
      {quoteError && <p className="feedback-error" role="alert">{quoteError.message}</p>}
      {quote && !quoteError && (
        <p className="feedback-good">
          Quote {quote.instrumentId}: bid {quote.bid} / offer {quote.offer}.
        </p>
      )}

      <h3>Execution</h3>
      <div className="controls">
        {/* cspell:ignore GBPUSD */}
        <label>ClientId <input defaultValue="client-1" /></label>
        <label>Instrument Class <select defaultValue="Futures"><option value="Spot">Spot</option><option value="Futures">Futures</option></select></label>
        <label>Instrument <input defaultValue="GBPUSD" /></label>
        <label>Side <select defaultValue="Buy"><option value="Buy">Buy</option><option value="Sell">Sell</option></select></label>
        <label>Qty <input defaultValue="250" /></label>
        <button
          onClick={(e) => {
            const row = e.currentTarget.parentElement!
            const inputs = row.querySelectorAll('input')
            const selects = row.querySelectorAll('select')
            placeExecution({
              clientId: inputs[0].value || 'client-1',
              instrumentClass: (selects[0] as HTMLSelectElement).value,
              order: {
                orderId: `ord-${Date.now()}`,
                instrumentId: inputs[1].value || 'GBPUSD',
                side: (selects[1] as HTMLSelectElement).value as OrderSide,
                qty: Number(inputs[2].value) || 0,
              },
            })
          }}
          disabled={placing}
        >
          Place Execution
        </button>
      </div>
      {executionError && <p className="feedback-error" role="alert">{executionError.message}</p>}
      {executionPlan && !executionError && (
        <p className="feedback-good">
          Executed {executionPlan.executedQty} @ {executionPlan.executedPrice ?? '—'} ({executionPlan.status}).
        </p>
      )}

      <h3>Plan (ord-001)</h3>
      {strategyLoading && <p>Loading…</p>}
      {plan && (
        <>
          <p>OrderId: <strong>{plan.orderId}</strong></p>
          <p>Status: <strong>{plan.status}</strong></p>
          <p>ExecutedQty: <strong>{plan.executedQty}</strong></p>
          <p>ExecutedPrice: <strong>{plan.executedPrice ?? '—'}</strong></p>
          <p>RejectionReason: <strong>{plan.rejectionReason ?? '—'}</strong></p>
        </>
      )}
    </section>
  )
}

// ---- Backend health: poll one lightweight endpoint; show a reconnecting banner when down ----
// The dev proxy returns 502 (or a network error) to every /api route while the Aspire
// services are stopped, which every screen's poll surfaces as an error. Rather than each
// screen spewing its own "No X found" plus console noise, we probe once and banner it.
function useBackendOnline(): boolean {
  const [online, setOnline] = useState(true)
  useEffect(() => {
    let cancelled = false
    const check = async () => {
      let ok = false
      try {
        // The /api/oms/clients handler requires a ClientType query param (returns 400 without it),
        // so probe with one — it 200s (possibly empty) whenever the OMS API is up.
        const res = await fetch('/api/oms/clients?type=Retail', { method: 'GET' })
        ok = res.ok
      } catch {
        ok = false
      }
      if (!cancelled) setOnline(ok)
    }
    check()
    const id = setInterval(check, 3000)
    return () => {
      cancelled = true
      clearInterval(id)
    }
  }, [])
  return online
}

// ---- Main App ----
type TabId = 'oms' | 'risk' | 'compliance' | 'pricing' | 'reference' | 'settlement' | 'tca' | 'strategy'

export default function App() {
  const [tab, setTab] = useState<TabId>('oms')
  const backendOnline = useBackendOnline()
  return (
    <QueryClientProvider client={queryClient}>
      <div className="workbench">
        <style>{styles}</style>
        {!backendOnline && (
          <div className="backend-offline" role="status">
            Backend reconnecting — API services are temporarily unavailable. Data on each screen is stale until they return.
          </div>
        )}
        <header>
          <h1>BEX Workbench</h1>
          <p>Internal trading &amp; strategy-management surface — blotter, risk, compliance, TCA, settlement, reference data, pricing, strategy.</p>
          <nav>
            <button onClick={() => setTab('oms')}>OMS</button>
            <button onClick={() => setTab('risk')}>Risk</button>
            <button onClick={() => setTab('compliance')}>Compliance</button>
            <button onClick={() => setTab('pricing')}>Pricing</button>
            <button onClick={() => setTab('reference')}>Reference Data</button>
            <button onClick={() => setTab('settlement')}>Settlement</button>
            <button onClick={() => setTab('tca')}>TCA</button>
            <button onClick={() => setTab('strategy')}>StrategyEngine</button>
          </nav>
        </header>

        <main className="panes">
          {tab === 'oms' && <OmsScreen />}
          {tab === 'risk' && <RiskScreen />}
          {tab === 'compliance' && <ComplianceScreen />}
          {tab === 'pricing' && <PricingScreen />}
          {tab === 'reference' && <ReferenceDataScreen />}
          {tab === 'settlement' && <SettlementScreen />}
          {tab === 'tca' && <TcaScreen />}
          {tab === 'strategy' && <StrategyScreen />}
        </main>
      </div>
    </QueryClientProvider>
  )
}

// ---- Styles ----
const styles = `
:root {
  --bg: #0f1419;
  --pane: #161c24;
  --text: #e6edf3;
  --muted: #8b98a5;
  --accent: #2f81f7;
  --good: #3fb950;
  --bad: #f85149;
}

* { box-sizing: border-box; }

body {
  margin: 0;
  background: var(--bg);
  color: var(--text);
  font: 14px/1.5 ui-sans-serif, system-ui, 'Segoe UI', sans-serif;
}

.workbench {
  max-width: 1100px;
  margin: 0 auto;
  padding: 1.5rem;
}

.backend-offline {
  margin: -1.5rem -1.5rem 1rem;
  padding: 0.6rem 1.5rem;
  background: #3a2d12;
  color: #f0c000;
  border-bottom: 1px solid #5a4510;
  font-weight: 600;
}

header h1 { margin: 0 0 0.25rem; font-size: 1.4rem; }
header p { margin: 0; color: var(--muted); }

nav { margin-top: 1rem; display: flex; gap: 0.5rem; }
nav button { flex: 1; }
nav button.active { background: var(--accent); }

.panes { margin-top: 1.5rem; display: grid; grid-template-columns: 1fr 1fr; gap: 1.5rem; }
@media (max-width: 760px) { .panes { grid-template-columns: 1fr; } }

section { background: var(--pane); border-radius: 8px; padding: 1rem 1.25rem; }
section h2 { margin: 0 0 0.75rem; font-size: 1.05rem; }

.controls { display: flex; flex-wrap: wrap; gap: 0.5rem 0.75rem; align-items: center; margin-bottom: 0.75rem; }
.controls label { display: flex; align-items: center; gap: 0.35rem; color: var(--muted); }
.controls input { background: var(--bg); border: 1px solid #2d333b; border-radius: 4px; color: var(--text); padding: 0.25rem 0.4rem; width: 5.5rem; }
controls select { background: var(--bg); border: 1px solid #2d333b; border-radius: 4px; color: var(--text); padding: 0.25rem 0.4rem; }

button { background: var(--accent); border: 0; border-radius: 4px; color: #fff; padding: 0.35rem 0.75rem; cursor: pointer; }
button:disabled { opacity: 0.5; cursor: default; }

table { width: 100%; border-collapse: collapse; }
th, td { text-align: left; padding: 0.25rem 0.4rem; border-bottom: 1px solid #2d333b; font-variant-numeric: tabular-nums; }
tr.latest td { background: rgba(47, 129, 247, 0.15); }
tr.critical td { background: rgba(248, 81, 73, 0.12); }

.error { color: var(--bad); }

.muted { margin: 0.25rem 0; color: var(--muted); }

.feedback-error { margin: 0.25rem 0 0; color: var(--bad); }
.feedback-good { margin: 0.25rem 0 0; color: var(--good); }
`