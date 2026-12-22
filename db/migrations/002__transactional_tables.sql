-- 002: transactional tables — Quotes, Orders, Trades.
-- Kept separate from 001 (reference data) so the two concerns can ship
-- independently; also exercises the migrator's version tracking on a real
-- second version.
-- Quotes: append-only, per the design doc. No UPDATE/DELETE path; the
-- table simply grows. (Day-partitioning is a Cloud SQL server-side
-- concern once it's provisioned, not a schema migration.)
IF OBJECT_ID('Quotes', 'U') IS NULL
BEGIN
    CREATE TABLE Quotes
    (
        QuoteId     NVARCHAR(36)   NOT NULL,  -- GUID, service-generated
        InstrumentId NVARCHAR(16)   NOT NULL,
        Bid         DECIMAL(18,6)  NOT NULL,
        Offer       DECIMAL(18,6)  NOT NULL,
        StrategyId  NVARCHAR(32)   NOT NULL,
        Version     NVARCHAR(16)   NOT NULL,
        ClientId    NVARCHAR(32)   NULL,       -- NULL when the quote was internal (e.g. own-book reprice)
        Timestamp   DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT PK_Quotes PRIMARY KEY (QuoteId),
        CONSTRAINT CK_Quotes_BidOffer CHECK (Offer >= Bid),
        CONSTRAINT FK_Quotes_Instrument FOREIGN KEY (InstrumentId) REFERENCES Instruments (InstrumentId)
    );

    -- High-volume table; the composite index mirrors the blotter's dominant
    -- query shape: "recent quotes for one instrument", newest first.
    CREATE INDEX IX_Quotes_Instrument_Time ON Quotes (InstrumentId, Timestamp DESC);
END
GO

-- Orders: source of truth for OMS. Status is persisted as the string name
-- (matches the API's JSON string-enum convention); the check constraint
-- keeps it honest until OMS owns the full lifecycle.
IF OBJECT_ID('Orders', 'U') IS NULL
BEGIN
    CREATE TABLE Orders
    (
        OrderId      NVARCHAR(36) NOT NULL,   -- GUID, service-generated
        ClientId     NVARCHAR(32) NOT NULL,
        InstrumentId NVARCHAR(16) NOT NULL,
        Side         NVARCHAR(8)  NOT NULL,    -- 'Buy' | 'Sell'
        Qty          DECIMAL(18,4) NOT NULL,
        Status       NVARCHAR(16) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('New'),
        CreatedAtUtc DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_Orders_CreatedAtUtc
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_Orders PRIMARY KEY (OrderId),
        CONSTRAINT CK_Orders_Side CHECK (Side IN ('Buy', 'Sell')),
        CONSTRAINT CK_Orders_Qty CHECK (Qty > 0),
        CONSTRAINT FK_Orders_Instrument FOREIGN KEY (InstrumentId) REFERENCES Instruments (InstrumentId)
    );

    CREATE INDEX IX_Orders_Client_Created ON Orders (ClientId, CreatedAtUtc DESC);
END
GO

-- Trades: one row per fill. SettlementDate is part of the doc's key columns
-- but the strategy engine never sets it — it's filled in by Settlement
-- post-trade, so it stays nullable here.
IF OBJECT_ID('Trades', 'U') IS NULL
BEGIN
    CREATE TABLE Trades
    (
        TradeId          NVARCHAR(36)  NOT NULL,  -- GUID, service-generated
        OrderId          NVARCHAR(36)  NOT NULL,
        ExecPrice        DECIMAL(18,6) NOT NULL,
        ExecQty          DECIMAL(18,4) NOT NULL,
        SettlementDate   DATE          NULL,
        TradeDateUtc     DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_Trades_TradeDateUtc
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_Trades PRIMARY KEY (TradeId),
        CONSTRAINT CK_Trades_ExecQty CHECK (ExecQty > 0),
        CONSTRAINT FK_Trades_Order FOREIGN KEY (OrderId) REFERENCES Orders (OrderId)
    );

    CREATE INDEX IX_Trades_Order ON Trades (OrderId);
END
GO
