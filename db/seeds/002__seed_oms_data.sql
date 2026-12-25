-- Seeds: OMS sample data (orders + their execution report trail).
-- Idempotent: re-running is a no-op (MERGE against existing keys).
--
-- Requires 003__oms_order_lifecycle.sql (dbo.Orders / dbo.ExecutionReports) and
-- 001__seed_reference_data.sql (Instruments) to have run — the migrator applies
-- all migrations before any seed, so the ordering is guaranteed.
--
-- Instrument FKs reference the seeded instruments; client-1 is the OMS client
-- seeded in OMS's in-memory store (clients are not persisted in SQL yet).
-- Fixed order ids (ord-20xx) and execution ids keep the MERGE deterministic.
IF OBJECT_ID ('Orders', 'U') IS NOT NULL BEGIN MERGE Orders AS tgt USING (
    VALUES
        (
            'ord-2001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'Buy',
            'Market',
            'Day',
            1000,
            NULL,
            'Working',
            '2026-01-02T08:15:00Z'
        ),
        (
            'ord-2002',
            'client-1',
            -- cspell:disable-next-line
            'USDJPY',
            'Sell',
            'Limit',
            'GTC',
            500,
            157.25,
            'New',
            '2026-01-02T08:20:00Z'
        ),
        (
            'ord-2003',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'Buy',
            'Market',
            'Day',
            250,
            NULL,
            'Filled',
            '2026-01-02T09:05:00Z'
        )
) AS src (
    OrderId,
    ClientId,
    InstrumentId,
    Side,
    Type,
    TimeInForce,
    Qty,
    LimitPrice,
    Status,
    CreatedAtUtc
) ON tgt.OrderId = src.OrderId WHEN NOT MATCHED THEN INSERT (
    OrderId,
    ClientId,
    InstrumentId,
    Side,
    Type,
    TimeInForce,
    Qty,
    LimitPrice,
    Status,
    CreatedAtUtc
)
VALUES
    (
        src.OrderId,
        src.ClientId,
        src.InstrumentId,
        src.Side,
        src.Type,
        src.TimeInForce,
        src.Qty,
        src.LimitPrice,
        src.Status,
        src.CreatedAtUtc
    );

END
GO
IF OBJECT_ID ('ExecutionReports', 'U') IS NOT NULL BEGIN MERGE ExecutionReports AS tgt USING (
    VALUES
        (
            'exec-2001-01',
            'ord-2001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'Buy',
            'Market',
            'Day',
            1000,
            NULL,
            'New',
            1000,
            0,
            NULL,
            NULL,
            NULL,
            NULL
        ),
        (
            'exec-2003-01',
            'ord-2003',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'Buy',
            'Market',
            'Day',
            250,
            NULL,
            'New',
            250,
            0,
            NULL,
            NULL,
            NULL,
            NULL
        ),
        (
            'exec-2003-02',
            'ord-2003',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'Buy',
            'Market',
            'Day',
            250,
            NULL,
            'Filled',
            0,
            250,
            1.284100,
            1.284100,
            250,
            NULL
        )
) AS src (
    ExecutionId,
    OrderId,
    ClientId,
    InstrumentId,
    Side,
    Type,
    TimeInForce,
    Qty,
    LimitPrice,
    Status,
    LeavesQty,
    CumQty,
    AvgPx,
    LastPx,
    LastQty,
    RejectReason
) ON tgt.ExecutionId = src.ExecutionId WHEN NOT MATCHED THEN INSERT (
    ExecutionId,
    OrderId,
    ClientId,
    InstrumentId,
    Side,
    Type,
    TimeInForce,
    Qty,
    LimitPrice,
    Status,
    LeavesQty,
    CumQty,
    AvgPx,
    LastPx,
    LastQty,
    RejectReason,
    TransactTime
)
VALUES
    (
        src.ExecutionId,
        src.OrderId,
        src.ClientId,
        src.InstrumentId,
        src.Side,
        src.Type,
        src.TimeInForce,
        src.Qty,
        src.LimitPrice,
        src.Status,
        src.LeavesQty,
        src.CumQty,
        src.AvgPx,
        src.LastPx,
        src.LastQty,
        src.RejectReason,
        '2026-01-02T09:05:02Z'
    );

END
GO