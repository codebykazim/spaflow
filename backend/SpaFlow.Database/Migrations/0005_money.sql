CREATE TABLE dbo.MembershipPlans
(
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId            INT            NOT NULL REFERENCES dbo.Tenants (Id),
    Name                NVARCHAR(120)  NOT NULL,
    Price               DECIMAL(12,2)  NOT NULL CHECK (Price >= 0),
    DurationDays        INT            NOT NULL CHECK (DurationDays BETWEEN 1 AND 3660),
    ServiceDiscountRate DECIMAL(5,4)   NOT NULL CHECK (ServiceDiscountRate BETWEEN 0 AND 1),
    BenefitsText        NVARCHAR(1000) NOT NULL,
    IsActive            BIT            NOT NULL,
    CONSTRAINT UQ_MembershipPlans_Tenant_Id UNIQUE (TenantId, Id)
);

CREATE TABLE dbo.Packages
(
    Id           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId     INT           NOT NULL REFERENCES dbo.Tenants (Id),
    Name         NVARCHAR(120) NOT NULL,
    ServiceId    INT           NOT NULL,
    SessionCount INT           NOT NULL CHECK (SessionCount BETWEEN 1 AND 200),
    Price        DECIMAL(12,2) NOT NULL CHECK (Price >= 0),
    ValidityDays INT           NOT NULL CHECK (ValidityDays BETWEEN 1 AND 3660),
    IsActive     BIT           NOT NULL,
    CONSTRAINT UQ_Packages_Tenant_Id UNIQUE (TenantId, Id),
    FOREIGN KEY (TenantId, ServiceId) REFERENCES dbo.Services (TenantId, Id)
);

CREATE TABLE dbo.TenantSequences
(
    TenantId  INT         NOT NULL REFERENCES dbo.Tenants (Id),
    Name      VARCHAR(20) NOT NULL,
    NextValue INT         NOT NULL,
    PRIMARY KEY (TenantId, Name)
);

CREATE TABLE dbo.Transactions
(
    Id              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId        INT           NOT NULL REFERENCES dbo.Tenants (Id),
    GuestId         INT           NULL,
    ReceiptNumber   VARCHAR(20)   NOT NULL,
    Status          VARCHAR(10)   NOT NULL DEFAULT ('Pending') CHECK (Status IN ('Pending','Paid','Refunded','Cancelled')),
    Subtotal        DECIMAL(12,2) NOT NULL,
    DiscountTotal   DECIMAL(12,2) NOT NULL,
    TaxRate         DECIMAL(5,4)  NOT NULL,
    TaxTotal        DECIMAL(12,2) NOT NULL,
    Total           DECIMAL(12,2) NOT NULL CHECK (Total >= 0),
    BusinessDate    DATE          NOT NULL,
    PaidAtUtc       DATETIME2(0)  NULL,
    IdempotencyKey  VARCHAR(64)   NULL,
    CreatedByUserId INT           NOT NULL,
    CreatedAtUtc    DATETIME2(0)  NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Transactions_Tenant_Id UNIQUE (TenantId, Id),
    CONSTRAINT UQ_Transactions_Receipt UNIQUE (TenantId, ReceiptNumber),
    FOREIGN KEY (TenantId, GuestId) REFERENCES dbo.Guests (TenantId, Id),
    FOREIGN KEY (TenantId, CreatedByUserId) REFERENCES dbo.Users (TenantId, Id)
);
CREATE UNIQUE INDEX UX_Transactions_Key ON dbo.Transactions (TenantId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL;
CREATE INDEX IX_Transactions_Date ON dbo.Transactions (TenantId, BusinessDate, Status);

CREATE TABLE dbo.PackagePurchases
(
    Id            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId      INT          NOT NULL,
    GuestId       INT          NOT NULL,
    PackageId     INT          NOT NULL,
    TransactionId INT          NOT NULL,
    SessionsTotal INT          NOT NULL,
    SessionsUsed  INT          NOT NULL DEFAULT (0),
    ExpiresOn     DATE         NOT NULL,
    VoidedAtUtc   DATETIME2(0) NULL,
    CHECK (SessionsUsed BETWEEN 0 AND SessionsTotal),
    CONSTRAINT UQ_PackagePurchases_Tenant_Id UNIQUE (TenantId, Id),
    FOREIGN KEY (TenantId, GuestId) REFERENCES dbo.Guests (TenantId, Id),
    FOREIGN KEY (TenantId, PackageId) REFERENCES dbo.Packages (TenantId, Id),
    FOREIGN KEY (TenantId, TransactionId) REFERENCES dbo.Transactions (TenantId, Id)
);

CREATE TABLE dbo.GuestMemberships
(
    Id            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId      INT          NOT NULL,
    GuestId       INT          NOT NULL,
    PlanId        INT          NOT NULL,
    TransactionId INT          NOT NULL,
    StartDate     DATE         NOT NULL,
    EndDate       DATE         NOT NULL,
    DiscountRate  DECIMAL(5,4) NOT NULL,
    Status        VARCHAR(10)  NOT NULL DEFAULT ('Active') CHECK (Status IN ('Active','Cancelled')),
    CHECK (EndDate >= StartDate),
    CONSTRAINT UQ_GuestMemberships_Tenant_Id UNIQUE (TenantId, Id),
    FOREIGN KEY (TenantId, GuestId) REFERENCES dbo.Guests (TenantId, Id),
    FOREIGN KEY (TenantId, PlanId) REFERENCES dbo.MembershipPlans (TenantId, Id),
    FOREIGN KEY (TenantId, TransactionId) REFERENCES dbo.Transactions (TenantId, Id)
);

CREATE TABLE dbo.TransactionItems
(
    Id                INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId          INT           NOT NULL,
    TransactionId     INT           NOT NULL,
    ItemType          VARCHAR(10)   NOT NULL,
    ServiceId         INT           NULL,
    PackageId         INT           NULL,
    PlanId            INT           NULL,
    AppointmentId     INT           NULL,
    PackagePurchaseId INT           NULL,  -- package session used to cover the line
    MembershipId      INT           NULL,  -- membership that discounted the line
    Description       NVARCHAR(200) NOT NULL,
    Quantity          INT           NOT NULL CHECK (Quantity BETWEEN 1 AND 20),
    UnitPrice         DECIMAL(12,2) NOT NULL,
    DiscountAmount    DECIMAL(12,2) NOT NULL,
    TaxAmount         DECIMAL(12,2) NOT NULL,
    LineTotal         DECIMAL(12,2) NOT NULL,
    CHECK ((ItemType = 'Service' AND ServiceId IS NOT NULL AND PackageId IS NULL AND PlanId IS NULL)
        OR (ItemType = 'Package' AND PackageId IS NOT NULL AND ServiceId IS NULL AND PlanId IS NULL)
        OR (ItemType = 'Membership' AND PlanId IS NOT NULL AND ServiceId IS NULL AND PackageId IS NULL)),
    FOREIGN KEY (TenantId, TransactionId) REFERENCES dbo.Transactions (TenantId, Id),
    FOREIGN KEY (TenantId, ServiceId) REFERENCES dbo.Services (TenantId, Id),
    FOREIGN KEY (TenantId, PackageId) REFERENCES dbo.Packages (TenantId, Id),
    FOREIGN KEY (TenantId, PlanId) REFERENCES dbo.MembershipPlans (TenantId, Id),
    FOREIGN KEY (TenantId, AppointmentId) REFERENCES dbo.Appointments (TenantId, Id),
    FOREIGN KEY (TenantId, PackagePurchaseId) REFERENCES dbo.PackagePurchases (TenantId, Id),
    FOREIGN KEY (TenantId, MembershipId) REFERENCES dbo.GuestMemberships (TenantId, Id),
    INDEX IX_TransactionItems_Transaction (TenantId, TransactionId),
    INDEX IX_TransactionItems_Appointment (TenantId, AppointmentId)
);

CREATE TABLE dbo.PackageUsage
(
    Id                INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId          INT          NOT NULL,
    PackagePurchaseId INT          NOT NULL,
    AppointmentId     INT          NOT NULL,
    TransactionId     INT          NOT NULL,
    UsedAtUtc         DATETIME2(0) NOT NULL,
    ReversedAtUtc     DATETIME2(0) NULL,
    FOREIGN KEY (TenantId, PackagePurchaseId) REFERENCES dbo.PackagePurchases (TenantId, Id),
    FOREIGN KEY (TenantId, AppointmentId) REFERENCES dbo.Appointments (TenantId, Id),
    FOREIGN KEY (TenantId, TransactionId) REFERENCES dbo.Transactions (TenantId, Id)
);
CREATE UNIQUE INDEX UX_PackageUsage_Appointment ON dbo.PackageUsage (AppointmentId) WHERE ReversedAtUtc IS NULL;

CREATE TABLE dbo.Payments
(
    Id               INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId         INT           NOT NULL,
    TransactionId    INT           NOT NULL,
    Method           VARCHAR(10)   NOT NULL CHECK (Method IN ('Cash','Card','Other')),
    Amount           DECIMAL(12,2) NOT NULL,  -- negative for a refund
    BusinessDate     DATE          NOT NULL,
    PaidAtUtc        DATETIME2(0)  NOT NULL,
    ReceivedByUserId INT           NOT NULL,
    FOREIGN KEY (TenantId, TransactionId) REFERENCES dbo.Transactions (TenantId, Id),
    FOREIGN KEY (TenantId, ReceivedByUserId) REFERENCES dbo.Users (TenantId, Id),
    INDEX IX_Payments_Date (TenantId, BusinessDate)
);
