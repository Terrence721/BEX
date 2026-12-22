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

// 400 body from the API's catch-all middleware
export interface ApiError {
  error: string;
}
