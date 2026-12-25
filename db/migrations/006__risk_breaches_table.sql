-- 006: Risk breach alert table.
--
-- 004 created RiskChecks (the check audit) and RiskLimits, but the Risk context's
-- breach alerts (BEX.Risk.Infrastructure.SqlRiskBreachRepository) persist to
-- dbo.RiskBreaches, which no migration ever created — so every /api/risk/breaches
-- endpoint failed with "Invalid object name 'dbo.RiskBreaches'" (500). This adds
-- that table. Additive and guarded, so it runs cleanly on a database where
-- 001-005 have already been applied.

IF OBJECT_ID('RiskBreaches', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RiskBreaches
    (
        BreachId       NVARCHAR(36)   NOT NULL,
        OrderId        NVARCHAR(36)   NOT NULL,
        ClientId       NVARCHAR(32)   NOT NULL,
        InstrumentId   NVARCHAR(16)   NOT NULL,
        CheckType      NVARCHAR(16)   NOT NULL,
        Severity       NVARCHAR(16)   NOT NULL,
        Reason         NVARCHAR(256)  NOT NULL,
        LimitValue     DECIMAL(18,4)  NOT NULL,
        ActualValue    DECIMAL(18,4)  NOT NULL,
        BreachedAtUtc  DATETIMEOFFSET(7) NOT NULL,
        IsAcknowledged BIT            NOT NULL CONSTRAINT DF_RiskBreaches_IsAcknowledged
            DEFAULT (0),
        CONSTRAINT PK_RiskBreaches PRIMARY KEY (BreachId),
        CONSTRAINT CK_RiskBreaches_Severity CHECK (Severity IN ('Warning', 'Critical'))
    );

    CREATE INDEX IX_RiskBreaches_Client_BreachedAt ON dbo.RiskBreaches (ClientId, BreachedAtUtc DESC);
    CREATE INDEX IX_RiskBreaches_IsAcknowledged ON dbo.RiskBreaches (IsAcknowledged, BreachedAtUtc DESC);
END
GO
