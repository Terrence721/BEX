// Wire types mirroring StrategyEngine.Api's DTO records and the domain
// records the endpoints return. Enums travel as strings on the wire
// (JsonStringEnumConverter), so OrderSide/ExecutionStatus are string unions.

export type OrderSide = 'Buy' | 'Sell';
export type ExecutionStatus = 'Filled' | 'Rejected';

export interface TickDto {
  instrumentId: string;
  bid: number;
  offer: number;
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

// POST /api/quotes -> domain Quote record
export interface Quote {
  instrumentId: string;
  bid: number;
  offer: number;
  timestamp: string; // DateTimeOffset ISO-8601
}

// POST /api/executions -> domain ExecutionPlan record
export interface ExecutionPlan {
  orderId: string;
  status: ExecutionStatus;
  executedQty: number;
  executedPrice: number | null;
  rejectionReason: string | null;
}

// POST /api/analytics/tca request -> TcaRecord (Analytics.Api, Phase 6.1)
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

// Analytics.Domain TcaRecord — computed slippage/shortfall properties travel on the wire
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

// Analytics.Domain TcaSummary
export interface TcaSummary {
  key: string;
  tradeCount: number;
  averageSlippageBps: number;
  totalImplementationShortfall: number;
  totalCommission: number;
  fromUtc: string;
  toUtc: string;
}

// Compliance.Domain SurveillanceAlert / RecordAlertRequest (Compliance.Api, Phase 7)
// Enums travel as strings on the wire (JsonStringEnumConverter), so severity is a string union.
export interface SurveillanceAlert {
  alertId: string;
  orderId: string;
  clientId: string;
  instrumentId: string;
  ruleId: string;
  checkType: string;
  severity: 'Warning' | 'Critical';
  reason: string;
  limitValue: number;
  actualValue: number;
  detectedAt: string; // DateTimeOffset ISO-8601
  isAcknowledged: boolean;
}

export interface RecordAlertRequest {
  orderId: string;
  clientId: string;
  instrumentId: string;
  ruleId: string;
  checkType: string;
  severity: 'Warning' | 'Critical';
  reason: string;
  limitValue: number;
  actualValue: number;
}

// 400 body from the API's catch-all middleware
export interface ApiError {
  error: string;
}
