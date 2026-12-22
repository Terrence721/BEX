-- 005: Pricing service tables.
--
-- Creates dbo.PricingQuotes (append-only audit of every computed price quote).
-- All changes are additive and guarded, so this runs cleanly on a database where
-- 001-004 have already been applied.

IF OBJECT_ID('PricingQuotes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PricingQuotes
    (
        QuoteId      NVARCHAR(36)   NOT NULL,
        InstrumentId NVARCHAR(16)   NOT NULL,
        BidPrice     DECIMAL(18,8)  NOT NULL,
        AskPrice     DECIMAL(18,8)  NOT NULL,
        MidPrice     DECIMAL(18,8)  NOT NULL,
        Model        NVARCHAR(16)   NOT NULL,
        QuotedAtUtc  DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_PricingQuotes_QuotedAtUtc
            -- cspell:ignore SYSDATETIMEOFFSET
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_PricingQuotes PRIMARY KEY (QuoteId),
        CONSTRAINT FK_PricingQuotes_Instrument FOREIGN KEY (InstrumentId) REFERENCES dbo.Instruments (InstrumentId),
        -- cspell:ignore Scholes
        CONSTRAINT CK_PricingQuotes_Model CHECK (Model IN ('BlackScholes', 'Binomial', 'MonteCarlo', 'Market'))
    );

    CREATE INDEX IX_PricingQuotes_Instrument_QuotedAt ON dbo.PricingQuotes (InstrumentId, QuotedAtUtc DESC);
    CREATE INDEX IX_PricingQuotes_Model ON dbo.PricingQuotes (Model);
END
GO
