// Wire types mirroring each bounded context's API DTO records. Enums travel as
// strings on the wire (JsonStringEnumConverter), so enum-typed fields are string
// unions. ISO-8601 datetime fields are strings; numbers are plain numbers.

// ---- OMS (Order Management System) ----
export type OrderSide = 'Buy' | 'Sell';
export type OrderType = 'Market' | 'Limit';
export type TimeInForce = 'Day' | 'GTC' | 'IOC' | 'FOK';
export type ClientType = 'Institutional' | 'Corporate' | 'Retail';
export type OrderStatus =
  | 'New'
  | 'PendingNew'
  | 'Working'
  | 'PartiallyFilled'
  | 'Filled'
  | 'Cancelled'
  | 'Rejected'
  | 'Expired'
  | 'PendingCancel'
  | 'PendingReplace';

export interface SubmitOrderDto {
  orderId: string;
  clientId: string;
  instrumentId: string;
  side: OrderSide;
  qty: number;
  type: OrderType;
  limitPrice?: number | null;
  timeInForce: TimeInForce;
}

export interface ReplaceOrderDto {
  newQty: number;
  newLimitPrice?: number | null;
}

export interface OnboardClientDto {
  clientId: string;
  name: string;
  type: ClientType;
  countryCode?: string | null;
  taxId?: string | null;
}

export interface UpdateClientDto {
  name?: string | null;
  type?: ClientType | null;
  countryCode?: string | null;
  taxId?: string | null;
  isActive?: boolean | null;
}

export interface Client {
  clientId: string;
  name: string;
  type: ClientType;
  countryCode?: string | null;
  taxId?: string | null;
  isActive: boolean;
  onboardedAt?: string | null;
}

export interface Order {
  orderId: string;
  clientId: string;
  instrumentId: string;
  side: OrderSide;
  qty: number;
  type: OrderType;
  limitPrice?: number | null;
  timeInForce: TimeInForce;
  status: OrderStatus;
  createdAt: string;
}

export interface ExecutionReport {
  orderId: string;
  clientId: string;
  instrumentId: string;
  side: OrderSide;
  type: OrderType;
  timeInForce: TimeInForce;
  qty: number;
  limitPrice?: number | null;
  status: OrderStatus;
  leavesQty: number;
  cumQty: number;
  avgPx?: number | null;
  lastPx?: number | null;
  lastQty?: number | null;
  executionId?: string | null;
  rejectReason?: string | null;
  transactTime: string;
}

// ---- Risk ----
export type RiskCheckType = 'CreditLimit' | 'MaxOrderSize' | 'PositionLimit' | 'KillSwitch';
export type RiskStatus = 'Pass' | 'Warning' | 'Fail';
export type RiskLimitType = 'CreditLimit' | 'MaxOrderSize' | 'PositionLimit';
export type RiskSeverity = 'Warning' | 'Critical';

export interface CheckRiskRequest {
  orderId: string;
  clientId: string;
  instrumentId: string;
  checkType?: RiskCheckType | null;
}

export interface RiskCheck {
  checkId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  checkType: RiskCheckType;
  status: RiskStatus;
  breachReason?: string | null;
  checkedAtUtc: string;
  checkedAt: string;
}

export interface RiskLimit {
  limitId: string;
  clientId: string;
  instrumentId?: string | null;
  limitType: RiskLimitType;
  limitValue: number;
  isActive: boolean;
  createdAtUtc: string;
  createdAt: string;
}

export interface SetRiskLimitRequest {
  limitId: string;
  clientId: string;
  instrumentId?: string | null;
  limitType: RiskLimitType;
  limitValue: number;
  isActive: boolean;
}

export interface CalculateCapitalRequest {
  clientId: string;
  exposureAtDefault: number;
  riskWeight: number;
}

export interface BaselIIICapital {
  clientId: string;
  exposureAtDefault: number;
  riskWeight: number;
  calculatedAtUtc: string;
  riskWeightedAssets: number;
  requiredCapital: number;
}

export interface RiskBreach {
  breachId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  checkType: RiskCheckType;
  severity: RiskSeverity;
  reason: string;
  limitValue: number;
  actualValue: number;
  breachedAtUtc: string;
  breachedAt: string;
  isAcknowledged: boolean;
}

// ---- Compliance ----
export interface RecordAlertRequest {
  orderId: string;
  clientId: string;
  instrumentId: string;
  ruleId: string;
  checkType: string;
  severity: RiskSeverity;
  reason: string;
  limitValue: number;
  actualValue: number;
}

export interface SurveillanceAlert {
  alertId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  ruleId: string;
  checkType: string;
  severity: RiskSeverity;
  reason: string;
  limitValue: number;
  actualValue: number;
  detectedAtUtc: string;
  detectedAt: string;
  isAcknowledged: boolean;
}

// ---- Pricing ----
// cspell:ignore Scholes
export type PricingModel = 'BlackScholes' | 'Binomial' | 'MonteCarlo' | 'Market';

export interface ComputeQuoteRequest {
  instrumentId: string;
  spotPrice: number;
  strikePrice: number;
  volatility: number;
  riskFreeRate: number;
  timeToExpiry: number;
  model: PricingModel;
}

export interface PricingQuote {
  quoteId: string;
  instrumentId: string;
  bidPrice: number;
  askPrice: number;
  midPrice: number;
  model: PricingModel;
  quotedAtUtc: string;
  quotedAt: string;
}

export interface FxReferenceRates {
  baseCurrency: string;
  rateDate: string;
  rates: Record<string, number>;
  fetchedAtUtc: string;
}

// ---- ReferenceData ----
export type InstrumentType =
  | 'FxSpot'
  | 'FxForward'
  | 'FxSwap'
  | 'FxOption'
  | 'MoneyMarket';

export interface RegisterCurrencyRequest {
  isoCode: string;
  name: string;
  decimalPlaces: number;
  minorUnitValue: number;
}

export interface Currency {
  isoCode: string;
  name: string;
  decimalPlaces: number;
  minorUnitValue: number;
  createdAtUtc: string;
  isActive: boolean;
}

export interface RegisterInstrumentRequest {
  instrumentId: string;
  symbol: string;
  baseCurrencyIso: string;
  quoteCurrencyIso: string;
  type: InstrumentType;
  minTradeSize: number;
  maxTradeSize: number;
  tickSize: number;
  venue: string;
  micCode: string;
}

export interface Instrument {
  instrumentId: string;
  symbol: string;
  baseCurrencyIso: string;
  quoteCurrencyIso: string;
  type: InstrumentType;
  minTradeSize: number;
  maxTradeSize: number;
  tickSize: number;
  venue: string;
  micCode: string;
  createdAtUtc: string;
  isActive: boolean;
  displayName: string;
}

export interface RegisterCountryRequest {
  isoCode: string;
  name: string;
  continent: string;
}

export interface Country {
  isoCode: string;
  name: string;
  continent: string;
  createdAtUtc: string;
}

export interface HolidayRequest {
  holidayId: string;
  calendarCode: string;
  date: string;
  description: string;
  region: string;
}

export interface RegisterHolidayCalendarRequest {
  calendarCode: string;
  name: string;
  region: string;
  weekendDays: string[];
  holidays: HolidayRequest[];
}

export interface HolidayCalendar {
  calendarCode: string;
  name: string;
  region: string;
  weekendDays: string[];
  holidays: HolidayRequest[];
  createdAtUtc: string;
}

// ---- Settlement ----
export type SettlementMethod = 'Cls' | 'Correspondent' | 'Bilateral';
export type SettlementStatus = 'Pending' | 'Confirmed' | 'Settled' | 'Failed';

export interface CreateInstructionRequest {
  tradeId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  side: OrderSide;
  execPrice: number;
  execQty: number;
  counterparty: string;
  ssiReference: string;
  method: SettlementMethod;
  settlementDateUtc?: string | null;
}

export interface FailInstructionRequest {
  reason: string;
}

export interface SettlementInstruction {
  settlementId: string;
  tradeId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  side: OrderSide;
  execPrice: number;
  execQty: number;
  counterparty: string;
  ssiReference: string;
  method: SettlementMethod;
  tradeDateUtc: string;
  settlementDateUtc: string;
  createdAt: string;
  status: SettlementStatus;
  confirmedAtUtc?: string | null;
  settledAtUtc?: string | null;
  failureReason?: string | null;
  notional: number;
  isFinal: boolean;
}

// ---- Analytics (TCA) ----
export interface RecordTcaRequest {
  tradeId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  arrivalPrice: number;
  executionPrice: number;
  quantity: number;
  commission: number;
}

export interface TcaRecord {
  tradeId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  arrivalPrice: number;
  executionPrice: number;
  quantity: number;
  commission: number;
  executedAtUtc: string;
  executedAt: string;
  slippage: number;
  slippageBps: number;
  implementationShortfall: number;
  implementationShortfallBps: number;
}

export interface TcaSummary {
  key: string;
  tradeCount: number;
  averageSlippageBps: number;
  totalImplementationShortfall: number;
  totalCommission: number;
  fromUtc: string;
  toUtc: string;
}

// ---- StrategyEngine ----
export interface TickDto {
  instrumentId: string;
  bid: number;
  offer: number;
}

export interface TickAckDto {
  instrumentId: string;
  bid: number;
  offer: number;
  timestamp: string;
}

export interface QuoteRequestDto {
  clientId: string;
  instrumentClass: string;
  instrumentId: string;
  requestedSize: number;
}

export interface OrderDto {
  orderId: string;
  instrumentId: string;
  side: OrderSide;
  qty: number;
}

export interface ExecutionRequestDto {
  clientId: string;
  instrumentClass: string;
  order: OrderDto;
}

export type ExecutionStatus = 'Filled' | 'PartiallyFilled' | 'Rejected';

export interface ExecutionPlan {
  orderId: string;
  status: ExecutionStatus;
  executedQty: number;
  executedPrice: number | null;
  rejectionReason: string | null;
}

export interface Quote {
  instrumentId: string;
  bid: number;
  offer: number;
  timestamp: string;
}

// 400 body from the API's catch-all middleware
export interface ApiError {
  error: string;
}
