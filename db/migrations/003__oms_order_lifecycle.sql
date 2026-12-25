-- cspell:ignore SYSDATETIMEOFFSET
-- 003: OMS order lifecycle.
--
-- 002 created dbo.Orders as a placeholder for OMS, with just enough columns for
-- the strategy engine's downstream consumers. The OMS itself needs more: a market
-- vs limit order needs Type and LimitPrice, cancellation/replacement semantics need
-- TimeInForce and CumQty, and the FIX-style execution report stream (MsgType=8)
-- has no table at all. This migration closes that gap.
--
-- All changes are additive and guarded, so this runs cleanly on a database where
-- 002 has already been applied. Existing orders are back-filled through column
-- defaults rather than rejected.
IF OBJECT_ID ('Orders', 'U') IS NULL BEGIN
-- Defensive: 002 should have created this. If it somehow did not, create the
-- full shape here so OMS never runs against a missing table.
CREATE TABLE
    Orders (
        OrderId NVARCHAR (36) NOT NULL,
        ClientId NVARCHAR (32) NOT NULL,
        InstrumentId NVARCHAR (16) NOT NULL,
        Side NVARCHAR (8) NOT NULL,
        Qty DECIMAL(18, 4) NOT NULL,
        Status NVARCHAR (16) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('New'),
        CreatedAtUtc DATETIMEOFFSET (7) NOT NULL CONSTRAINT DF_Orders_CreatedAtUtc DEFAULT (SYSDATETIMEOFFSET ()),
        CONSTRAINT PK_Orders PRIMARY KEY (OrderId),
        CONSTRAINT CK_Orders_Side CHECK (Side IN ('Buy', 'Sell')),
        CONSTRAINT CK_Orders_Qty CHECK (Qty > 0),
        CONSTRAINT FK_Orders_Instrument FOREIGN KEY (InstrumentId) REFERENCES Instruments (InstrumentId)
    );

CREATE INDEX IX_Orders_Client_Created ON Orders (ClientId, CreatedAtUtc DESC);

END
GO
-- Type / TimeInForce / LimitPrice: the order's own terms.
--
-- LimitPrice is intentionally nullable — a market order has one only when the OMS
-- supplies a protection price. Side is already constrained to Buy|Sell by 002.
IF COL_LENGTH ('dbo.Orders', 'Type') IS NULL
ALTER TABLE dbo.Orders ADD Type NVARCHAR (8) NOT NULL CONSTRAINT DF_Orders_Type DEFAULT ('Market');

GO
IF COL_LENGTH ('dbo.Orders', 'TimeInForce') IS NULL
ALTER TABLE dbo.Orders ADD TimeInForce NVARCHAR (8) NOT NULL CONSTRAINT DF_Orders_TimeInForce DEFAULT ('Day');

GO
IF COL_LENGTH ('dbo.Orders', 'LimitPrice') IS NULL
ALTER TABLE dbo.Orders ADD LimitPrice DECIMAL(18, 6) NULL;

GO
-- Status and Side are stored as enum names, matching the API's string-enum JSON
-- convention. 002 constrained Side; constrain Status to the OMS lifecycle so a bad
-- write fails at the boundary instead of surfacing as an Enum.Parse failure later.
IF NOT EXISTS (
    SELECT
        1
    FROM
        sys.check_constraints
    WHERE
        parent_object_id = OBJECT_ID ('dbo.Orders')
        AND name = 'CK_Orders_Status'
)
ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Status CHECK (
    Status IN (
        'New',
        'PendingNew',
        'Working',
        'PartiallyFilled',
        'Filled',
        'Cancelled',
        'Rejected',
        'Expired',
        'PendingCancel',
        'PendingReplace'
    )
);

GO
IF NOT EXISTS (
    SELECT
        1
    FROM
        sys.check_constraints
    WHERE
        parent_object_id = OBJECT_ID ('dbo.Orders')
        AND name = 'CK_Orders_Type'
)
ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_Type CHECK (Type IN ('Market', 'Limit'));

GO
IF NOT EXISTS (
    SELECT
        1
    FROM
        sys.check_constraints
    WHERE
        parent_object_id = OBJECT_ID ('dbo.Orders')
        AND name = 'CK_Orders_TimeInForce'
)
ALTER TABLE dbo.Orders ADD CONSTRAINT CK_Orders_TimeInForce CHECK (TimeInForce IN ('Day', 'GTC', 'IOC', 'FOK'));

GO
-- The OMS reads and writes these three together on every replace, and filters open
-- orders by client + status. The 002 index (ClientId, CreatedAtUtc DESC) does not
-- cover the status filter, so add one that does.
IF NOT EXISTS (
    SELECT
        1
    FROM
        sys.indexes
    WHERE
        name = 'IX_Orders_Client_Status'
        AND object_id = OBJECT_ID ('dbo.Orders')
) CREATE INDEX IX_Orders_Client_Status ON dbo.Orders (ClientId, Status);

GO
IF NOT EXISTS (
    SELECT
        1
    FROM
        sys.indexes
    WHERE
        name = 'IX_Orders_Status'
        AND object_id = OBJECT_ID ('dbo.Orders')
) CREATE INDEX IX_Orders_Status ON dbo.Orders (Status);

GO
-- ExecutionReports: append-only audit of every state change, one row per
-- FIX ExecutionReport (MsgType=8). Nothing here is UPDATEd — the current truth
-- lives in Orders; this table is the history, which is what the blotter and
-- any later reconciliation play back.
IF OBJECT_ID ('ExecutionReports', 'U') IS NULL BEGIN
CREATE TABLE
    ExecutionReports (
        ExecutionId NVARCHAR (36) NOT NULL, -- GUID, service-generated
        OrderId NVARCHAR (36) NOT NULL,
        ClientId NVARCHAR (32) NOT NULL,
        InstrumentId NVARCHAR (16) NOT NULL,
        Side NVARCHAR (8) NOT NULL,
        Type NVARCHAR (8) NOT NULL,
        TimeInForce NVARCHAR (8) NOT NULL,
        Qty DECIMAL(18, 4) NOT NULL,
        LimitPrice DECIMAL(18, 6) NULL,
        Status NVARCHAR (16) NOT NULL,
        LeavesQty DECIMAL(18, 4) NOT NULL,
        CumQty DECIMAL(18, 4) NOT NULL,
        AvgPx DECIMAL(18, 6) NULL,
        LastPx DECIMAL(18, 6) NULL,
        LastQty DECIMAL(18, 4) NULL,
        RejectReason NVARCHAR (256) NULL,
        TransactTime DATETIMEOFFSET (7) NOT NULL CONSTRAINT DF_ExecutionReports_TransactTime DEFAULT (SYSDATETIMEOFFSET ()),
        CONSTRAINT PK_ExecutionReports PRIMARY KEY (ExecutionId),
        CONSTRAINT FK_ExecutionReports_Order FOREIGN KEY (OrderId) REFERENCES Orders (OrderId)
    );

-- Dominant query shape: the report stream for one order, oldest first.
CREATE INDEX IX_ExecutionReports_Order_Time ON ExecutionReports (OrderId, TransactTime);

END
GO