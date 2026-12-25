-- 004: Risk service tables.
--
-- Creates dbo.RiskChecks (append-only audit of every pre-trade/post-trade risk check)
-- and dbo.RiskLimits (configurable per-client, per-instrument risk limits).
-- All changes are additive and guarded, so this runs cleanly on a database where
-- 001-003 have already been applied.

IF OBJECT_ID('RiskChecks', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RiskChecks
    (
        CheckId      NVARCHAR(36)   NOT NULL,
        OrderId      NVARCHAR(36)   NOT NULL,
        ClientId     NVARCHAR(32)   NOT NULL,
        InstrumentId NVARCHAR(16)   NOT NULL,
        CheckType    NVARCHAR(16)   NOT NULL,
        Status       NVARCHAR(8)    NOT NULL,
        BreachReason NVARCHAR(256)  NULL,
        CheckedAtUtc DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_RiskChecks_CheckedAtUtc
            -- cspell:ignore SYSDATETIMEOFFSET
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_RiskChecks PRIMARY KEY (CheckId),
        CONSTRAINT FK_RiskChecks_Order FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId),
        CONSTRAINT CK_RiskChecks_CheckType CHECK (CheckType IN ('CreditLimit', 'MaxOrderSize', 'PositionLimit', 'KillSwitch')),
        CONSTRAINT CK_RiskChecks_Status CHECK (Status IN ('Pass', 'Warning', 'Fail'))
    );

    CREATE INDEX IX_RiskChecks_OrderId ON dbo.RiskChecks (OrderId);
    CREATE INDEX IX_RiskChecks_Client_CheckedAt ON dbo.RiskChecks (ClientId, CheckedAtUtc DESC);
    CREATE INDEX IX_RiskChecks_Status ON dbo.RiskChecks (Status);
END
GO

IF OBJECT_ID('RiskLimits', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RiskLimits
    (
        LimitId     NVARCHAR(36)   NOT NULL,
        ClientId    NVARCHAR(32)   NOT NULL,
        InstrumentId NVARCHAR(16)  NULL,  -- NULL means applies to all instruments for the client
        LimitType   NVARCHAR(16)   NOT NULL,
        LimitValue  DECIMAL(18,4)  NOT NULL,
        IsActive    BIT            NOT NULL CONSTRAINT DF_RiskLimits_IsActive DEFAULT (1),
        CreatedAtUtc DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_RiskLimits_CreatedAtUtc
            DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_RiskLimits PRIMARY KEY (LimitId),
        CONSTRAINT FK_RiskLimits_Instrument FOREIGN KEY (InstrumentId) REFERENCES dbo.Instruments (InstrumentId),
        CONSTRAINT CK_RiskLimits_LimitType CHECK (LimitType IN ('CreditLimit', 'MaxOrderSize', 'PositionLimit')),
        CONSTRAINT CK_RiskLimits_LimitValue CHECK (LimitValue > 0)
    );

    CREATE INDEX IX_RiskLimits_Client_Active ON dbo.RiskLimits (ClientId, IsActive);
    CREATE INDEX IX_RiskLimits_LimitType ON dbo.RiskLimits (LimitType);
END
GO
