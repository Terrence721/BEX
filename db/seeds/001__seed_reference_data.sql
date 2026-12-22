-- Seeds: Strategy Engine reference data.
-- Idempotent: re-running is a no-op (MERGE against existing keys).
-- Mirrors the in-memory DI seeding in StrategyEngine.Api/Program.cs,
-- so the same client/instrument/strategy combinations work either way
-- until Cloud SQL replaces the in-memory repositories (the follow-up
-- to this migration work).
--
-- Run after 001/002, or the migrator's seed phase runs these same files
-- automatically.

-- Instruments: the pairs the in-memory provider's test fixtures use.
IF OBJECT_ID('Instruments', 'U') IS NOT NULL
BEGIN
    MERGE Instruments AS tgt
    USING (
        VALUES
            ('EURUSD', 'EURUSD', 'Spot',  100000, 0.0001),
            ('USDJPY', 'USDJPY', 'Spot',   100000, 0.01),
            ('GBPUSD', 'GBPUSD', 'Spot',    50000, 0.0001)
    ) AS src (InstrumentId, CcyPair, TenorType, LotSize, TickSize)
    ON tgt.InstrumentId = src.InstrumentId
    WHEN NOT MATCHED THEN
        INSERT (InstrumentId, CcyPair, TenorType, LotSize, TickSize)
        VALUES (src.InstrumentId, src.CcyPair, src.TenorType, src.LotSize, src.TickSize);
END
GO

-- StrategyAssignments: exactly the rows Program.cs seeds the in-memory
-- repository with. Version '1.0', effective from Unix epoch (the
-- in-memory seed uses DateTimeOffset.UnixEpoch, so the rows are valid
-- for "now").
IF OBJECT_ID('StrategyAssignments', 'U') IS NOT NULL
BEGIN
    MERGE StrategyAssignments AS tgt
    USING (
        VALUES
            ('client-1', 'Spot',    'mm-1',   '1.0'),
            ('client-1', 'Futures', 'twap-1', '1.0')
    ) AS src (ClientId, InstrumentClass, StrategyId, Version)
    ON tgt.ClientId = src.ClientId
       AND tgt.InstrumentClass = src.InstrumentClass
       AND tgt.StrategyId = src.StrategyId
       AND tgt.Version = src.Version
    WHEN NOT MATCHED THEN
        INSERT (ClientId, InstrumentClass, StrategyId, Version, EffectiveFrom)
        VALUES (src.ClientId, src.InstrumentClass, src.StrategyId, src.Version, '1970-01-01T00:00:00Z');
END
GO
