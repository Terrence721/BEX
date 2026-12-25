-- 001: reference data — Instruments + StrategyAssignments.
-- 002 carries the transactional tables (Quotes, Orders, Trades).

-- Instruments: reference data. Replicated read-only into other services;
-- the replication mechanism itself is out of scope for this migration.
IF OBJECT_ID('Instruments', 'U') IS NULL
BEGIN
    CREATE TABLE Instruments
    (
        InstrumentId NVARCHAR(16)  NOT NULL PRIMARY KEY, -- e.g. 'EURUSD', 'USDCNY'
        CcyPair      NVARCHAR(8)   NOT NULL,             -- 'EURUSD'
        TenorType    NVARCHAR(16)   NOT NULL,             -- 'Spot', 'FxForward', 'FxSwap'
        LotSize      DECIMAL(18,4) NOT NULL CONSTRAINT DF_Instruments_LotSize DEFAULT (0),
        TickSize     DECIMAL(18,8) NOT NULL CONSTRAINT DF_Instruments_TickSize DEFAULT (0),
        IsActive     BIT           NOT NULL CONSTRAINT DF_Instruments_IsActive DEFAULT (1)
    );

    CREATE UNIQUE INDEX UX_Instruments_CcyPair_Tenor ON Instruments (CcyPair, TenorType);
END
GO

-- StrategyAssignments: drives runtime strategy selection.
-- (ClientId, InstrumentClass) is the resolution key the factory uses —
-- IQuotingStrategyFactory / IExecutionStrategyFactory both look this up.
-- One client + instrument class may carry multiple versions; the most
-- recently effective one wins at resolve time (see 002 for the query).
IF OBJECT_ID('StrategyAssignments', 'U') IS NULL
BEGIN
    CREATE TABLE StrategyAssignments
    (
        ClientId        NVARCHAR(32) NOT NULL,
        InstrumentClass NVARCHAR(32) NOT NULL,
        StrategyId      NVARCHAR(32) NOT NULL,
        Version         NVARCHAR(16) NOT NULL,
        EffectiveFrom   DATETIMEOFFSET(7) NOT NULL,
        CreatedAtUtc    DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_StrategyAssignments_CreatedAtUtc
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_StrategyAssignments PRIMARY KEY (ClientId, InstrumentClass, StrategyId, Version),
        CONSTRAINT CK_StrategyAssignments_EffectiveFrom CHECK (EffectiveFrom <= SYSDATETIMEOFFSET())
    );

    CREATE INDEX IX_StrategyAssignments_Resolve ON StrategyAssignments (ClientId, InstrumentClass, EffectiveFrom DESC);
END
GO
GO
