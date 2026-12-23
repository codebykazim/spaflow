CREATE TABLE dbo.Tenants
(
    Id                   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tenants PRIMARY KEY,
    Name                 NVARCHAR(150)     NOT NULL,
    Slug                 VARCHAR(80)       NOT NULL CONSTRAINT UQ_Tenants_Slug UNIQUE,
    TimeZoneId           VARCHAR(64)       NOT NULL,
    CurrencyCode         CHAR(3)           NOT NULL,
    TaxRate              DECIMAL(5,4)      NOT NULL CONSTRAINT DF_Tenants_TaxRate DEFAULT (0),
    MaxStaffDiscountRate DECIMAL(5,4)      NOT NULL CONSTRAINT DF_Tenants_MaxDiscount DEFAULT (0),
    SubscriptionPlan     VARCHAR(30)       NOT NULL CONSTRAINT DF_Tenants_Plan DEFAULT ('Standard'),
    Status               VARCHAR(20)       NOT NULL CONSTRAINT DF_Tenants_Status DEFAULT ('Active'),
    CreatedAtUtc         DATETIME2(0)      NOT NULL CONSTRAINT DF_Tenants_Created DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc         DATETIME2(0)      NOT NULL CONSTRAINT DF_Tenants_Updated DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT CK_Tenants_Status CHECK (Status IN ('Active', 'Suspended')),
    CONSTRAINT CK_Tenants_TaxRate CHECK (TaxRate BETWEEN 0 AND 1),
    CONSTRAINT CK_Tenants_MaxDiscount CHECK (MaxStaffDiscountRate BETWEEN 0 AND 1)
);
