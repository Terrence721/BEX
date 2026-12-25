-- Seeds: Risk limits, risk checks, risk breaches, and pricing quotes.
-- Idempotent: re-running is a no-op (MERGE against existing keys).
--
-- Requires 002__seed_oms_data.sql (dbo.Orders ord-200x — RiskChecks FK),
-- 004__risk_tables.sql (RiskChecks / RiskLimits),
-- 005__pricing_tables.sql (PricingQuotes), and
-- 006__risk_breaches_table.sql (RiskBreaches) to have run — the migrator
-- applies all migrations before any seed, so the ordering is guaranteed.
--
-- Instrument ids reference the instruments seeded in 001__seed_reference_data.sql
-- cspell:disable-next-line
-- (EURUSD / USDJPY / GBPUSD). client-1 is the OMS client seeded in OMS's
-- in-memory store. Fixed ids keep the MERGEs deterministic.
IF OBJECT_ID ('RiskLimits', 'U') IS NOT NULL BEGIN MERGE RiskLimits AS tgt USING (
    VALUES
        (
            'lim-credit-001',
            'client-1',
            NULL,
            'CreditLimit',
            10000000,
            1,
            '2026-01-02T07:00:00Z'
        ),
        (
            -- cspell:disable-next-line
            'lim-maxorder-001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'MaxOrderSize',
            1000000,
            1,
            '2026-01-02T07:00:00Z'
        ),
        (
            -- cspell:disable-next-line
            'lim-poslimit-001',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'PositionLimit',
            500000,
            1,
            '2026-01-02T07:00:00Z'
        )
) AS src (
    LimitId,
    ClientId,
    InstrumentId,
    LimitType,
    LimitValue,
    IsActive,
    CreatedAtUtc
) ON tgt.LimitId = src.LimitId WHEN NOT MATCHED THEN INSERT (
    LimitId,
    ClientId,
    InstrumentId,
    LimitType,
    LimitValue,
    IsActive,
    CreatedAtUtc
)
VALUES
    (
        src.LimitId,
        src.ClientId,
        src.InstrumentId,
        src.LimitType,
        src.LimitValue,
        src.IsActive,
        src.CreatedAtUtc
    );

END GO IF OBJECT_ID ('RiskChecks', 'U') IS NOT NULL BEGIN MERGE RiskChecks AS tgt USING (
    VALUES
        (
            'chk-2001-credit',
            'ord-2001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'CreditLimit',
            'Pass',
            NULL,
            '2026-01-02T08:15:01Z'
        ),
        (
            -- cspell:disable-next-line
            'chk-2001-maxsize',
            'ord-2001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'MaxOrderSize',
            'Pass',
            NULL,
            '2026-01-02T08:15:01Z'
        ),
        (
            'chk-2003-position',
            'ord-2003',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'PositionLimit',
            'Warning',
            -- cspell:disable-next-line
            'Position would reach 512,500, above the 500,000 GBPUSD limit',
            '2026-01-02T09:05:03Z'
        )
) AS src (
    CheckId,
    OrderId,
    ClientId,
    InstrumentId,
    CheckType,
    Status,
    BreachReason,
    CheckedAtUtc
) ON tgt.CheckId = src.CheckId WHEN NOT MATCHED THEN INSERT (
    CheckId,
    OrderId,
    ClientId,
    InstrumentId,
    CheckType,
    Status,
    BreachReason,
    CheckedAtUtc
)
VALUES
    (
        src.CheckId,
        src.OrderId,
        src.ClientId,
        src.InstrumentId,
        src.CheckType,
        src.Status,
        src.BreachReason,
        src.CheckedAtUtc
    );

END GO IF OBJECT_ID ('RiskBreaches', 'U') IS NOT NULL BEGIN MERGE RiskBreaches AS tgt USING (
    VALUES
        (
            'breach-2003-01',
            'ord-2003',
            'client-1',
            -- cspell:disable-next-line
            'GBPUSD',
            'PositionLimit',
            'Critical',
            -- cspell:disable-next-line
            'Client position 512,500 exceeds the 500,000 GBPUSD position limit',
            500000,
            512500,
            '2026-01-02T09:05:10Z',
            0
        ),
        (
            'breach-2001-01',
            'ord-2001',
            'client-1',
            -- cspell:disable-next-line
            'EURUSD',
            'MaxOrderSize',
            'Warning',
            -- cspell:disable-next-line
            'Order size 1,000,000 at the 1,000,000 EURUSD maximum',
            1000000,
            1000000,
            '2026-01-02T08:15:05Z',
            1
        )
) AS src (
    BreachId,
    OrderId,
    ClientId,
    InstrumentId,
    CheckType,
    Severity,
    Reason,
    LimitValue,
    ActualValue,
    BreachedAtUtc,
    IsAcknowledged
) ON tgt.BreachId = src.BreachId WHEN NOT MATCHED THEN INSERT (
    BreachId,
    OrderId,
    ClientId,
    InstrumentId,
    CheckType,
    Severity,
    Reason,
    LimitValue,
    ActualValue,
    BreachedAtUtc,
    IsAcknowledged
)
VALUES
    (
        src.BreachId,
        src.OrderId,
        src.ClientId,
        src.InstrumentId,
        src.CheckType,
        src.Severity,
        src.Reason,
        src.LimitValue,
        src.ActualValue,
        src.BreachedAtUtc,
        src.IsAcknowledged
    );

END GO IF OBJECT_ID ('PricingQuotes', 'U') IS NOT NULL BEGIN MERGE PricingQuotes AS tgt USING (
    VALUES
        (
            'q-2001',
            -- cspell:disable-next-line
            'EURUSD',
            1.17950000,
            1.18050000,
            1.18000000,
            -- cspell:disable-next-line
            'BlackScholes',
            '2026-01-02T08:30:00Z'
        ),
        (
            'q-2002',
            -- cspell:disable-next-line
            'GBPUSD',
            1.28350000,
            1.28470000,
            1.28410000,
            -- cspell:disable-next-line
            'BlackScholes',
            '2026-01-02T09:10:00Z'
        ),
        (
            'q-2003',
            -- cspell:disable-next-line
            'USDJPY',
            157.20000000,
            157.30000000,
            157.25000000,
            'Market',
            '2026-01-02T08:45:00Z'
        ),
        (
            'q-2004',
            -- cspell:disable-next-line
            'EURUSD',
            1.17900000,
            1.18100000,
            1.18000000,
            'Binomial',
            '2026-01-02T09:15:00Z'
        )
) AS src (
    QuoteId,
    InstrumentId,
    BidPrice,
    AskPrice,
    MidPrice,
    Model,
    QuotedAtUtc
) ON tgt.QuoteId = src.QuoteId WHEN NOT MATCHED THEN INSERT (
    QuoteId,
    InstrumentId,
    BidPrice,
    AskPrice,
    MidPrice,
    Model,
    QuotedAtUtc
)
VALUES
    (
        src.QuoteId,
        src.InstrumentId,
        src.BidPrice,
        src.AskPrice,
        src.MidPrice,
        src.Model,
        src.QuotedAtUtc
    );

END GO