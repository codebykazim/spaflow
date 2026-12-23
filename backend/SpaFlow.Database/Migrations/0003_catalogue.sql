CREATE TABLE dbo.ServiceCategories
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceCategories PRIMARY KEY,
    TenantId     INT           NOT NULL CONSTRAINT FK_ServiceCategories_Tenants REFERENCES dbo.Tenants (Id),
    Name         NVARCHAR(80)  NOT NULL,
    CreatedAtUtc DATETIME2(0)  NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_ServiceCategories_Name UNIQUE (TenantId, Name),
    CONSTRAINT UQ_ServiceCategories_Tenant_Id UNIQUE (TenantId, Id)
);

CREATE TABLE dbo.RoomTypes
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RoomTypes PRIMARY KEY,
    TenantId     INT           NOT NULL CONSTRAINT FK_RoomTypes_Tenants REFERENCES dbo.Tenants (Id),
    Name         NVARCHAR(80)  NOT NULL,
    CreatedAtUtc DATETIME2(0)  NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_RoomTypes_Name UNIQUE (TenantId, Name),
    CONSTRAINT UQ_RoomTypes_Tenant_Id UNIQUE (TenantId, Id)
);

-- Child rows reference (TenantId, Id), so the database itself refuses a link across spas.
CREATE TABLE dbo.Services
(
    Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Services PRIMARY KEY,
    TenantId           INT            NOT NULL CONSTRAINT FK_Services_Tenants REFERENCES dbo.Tenants (Id),
    CategoryId         INT            NOT NULL,
    RequiredRoomTypeId INT            NOT NULL,
    Name               NVARCHAR(120)  NOT NULL,
    Description        NVARCHAR(1000) NOT NULL,
    DurationMinutes    INT            NOT NULL CONSTRAINT CK_Services_Duration CHECK (DurationMinutes BETWEEN 5 AND 480),
    Price              DECIMAL(12,2)  NOT NULL CONSTRAINT CK_Services_Price CHECK (Price >= 0),
    IsActive           BIT            NOT NULL,
    DeletedAtUtc       DATETIME2(0)   NULL,
    CreatedAtUtc       DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc       DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Services_Tenant_Id UNIQUE (TenantId, Id),
    CONSTRAINT FK_Services_Category FOREIGN KEY (TenantId, CategoryId) REFERENCES dbo.ServiceCategories (TenantId, Id),
    CONSTRAINT FK_Services_RoomType FOREIGN KEY (TenantId, RequiredRoomTypeId) REFERENCES dbo.RoomTypes (TenantId, Id)
);

CREATE TABLE dbo.Rooms
(
    Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Rooms PRIMARY KEY,
    TenantId          INT           NOT NULL CONSTRAINT FK_Rooms_Tenants REFERENCES dbo.Tenants (Id),
    Name              NVARCHAR(80)  NOT NULL,
    RoomTypeId        INT           NOT NULL,
    Capacity          INT           NOT NULL CONSTRAINT CK_Rooms_Capacity CHECK (Capacity BETWEEN 1 AND 100),
    OperationalStatus VARCHAR(20)   NOT NULL DEFAULT ('Active')
        CONSTRAINT CK_Rooms_Status CHECK (OperationalStatus IN ('Active', 'Maintenance', 'Inactive')),
    DeletedAtUtc      DATETIME2(0)  NULL,
    CreatedAtUtc      DATETIME2(0)  NOT NULL DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc      DATETIME2(0)  NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Rooms_Tenant_Id UNIQUE (TenantId, Id),
    CONSTRAINT FK_Rooms_Type FOREIGN KEY (TenantId, RoomTypeId) REFERENCES dbo.RoomTypes (TenantId, Id)
);
CREATE UNIQUE INDEX UX_Rooms_Name ON dbo.Rooms (TenantId, Name) WHERE DeletedAtUtc IS NULL;

CREATE TABLE dbo.Therapists
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Therapists PRIMARY KEY,
    TenantId     INT            NOT NULL CONSTRAINT FK_Therapists_Tenants REFERENCES dbo.Tenants (Id),
    UserId       INT            NULL,
    FirstName    NVARCHAR(80)   NOT NULL,
    LastName     NVARCHAR(80)   NOT NULL,
    Email        NVARCHAR(254)  NULL,
    Phone        NVARCHAR(30)   NOT NULL,
    Bio          NVARCHAR(1000) NULL,
    IsActive     BIT            NOT NULL,
    DeletedAtUtc DATETIME2(0)   NULL,
    CreatedAtUtc DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Therapists_Tenant_Id UNIQUE (TenantId, Id),
    CONSTRAINT FK_Therapists_User FOREIGN KEY (TenantId, UserId) REFERENCES dbo.Users (TenantId, Id)
);
CREATE UNIQUE INDEX UX_Therapists_User ON dbo.Therapists (TenantId, UserId) WHERE DeletedAtUtc IS NULL AND UserId IS NOT NULL;

CREATE TABLE dbo.TherapistServices
(
    TenantId    INT NOT NULL,
    TherapistId INT NOT NULL,
    ServiceId   INT NOT NULL,
    CONSTRAINT PK_TherapistServices PRIMARY KEY (TherapistId, ServiceId),
    FOREIGN KEY (TenantId, TherapistId) REFERENCES dbo.Therapists (TenantId, Id),
    FOREIGN KEY (TenantId, ServiceId) REFERENCES dbo.Services (TenantId, Id)
);

CREATE TABLE dbo.RoomServices
(
    TenantId  INT NOT NULL,
    RoomId    INT NOT NULL,
    ServiceId INT NOT NULL,
    CONSTRAINT PK_RoomServices PRIMARY KEY (RoomId, ServiceId),
    FOREIGN KEY (TenantId, RoomId) REFERENCES dbo.Rooms (TenantId, Id),
    FOREIGN KEY (TenantId, ServiceId) REFERENCES dbo.Services (TenantId, Id)
);

CREATE TABLE dbo.TherapistSchedules
(
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId    INT     NOT NULL,
    TherapistId INT     NOT NULL,
    DayOfWeek   TINYINT NOT NULL CHECK (DayOfWeek BETWEEN 0 AND 6),
    StartTime   TIME(0) NOT NULL,
    EndTime     TIME(0) NOT NULL,
    CHECK (EndTime > StartTime),
    UNIQUE (TherapistId, DayOfWeek, StartTime),
    FOREIGN KEY (TenantId, TherapistId) REFERENCES dbo.Therapists (TenantId, Id)
);

CREATE TABLE dbo.TherapistBreaks
(
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId    INT     NOT NULL,
    TherapistId INT     NOT NULL,
    DayOfWeek   TINYINT NOT NULL CHECK (DayOfWeek BETWEEN 0 AND 6),
    StartTime   TIME(0) NOT NULL,
    EndTime     TIME(0) NOT NULL,
    CHECK (EndTime > StartTime),
    FOREIGN KEY (TenantId, TherapistId) REFERENCES dbo.Therapists (TenantId, Id)
);

CREATE TABLE dbo.TherapistTimeOff
(
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantId    INT           NOT NULL,
    TherapistId INT           NOT NULL,
    StartDate   DATE          NOT NULL,
    EndDate     DATE          NOT NULL,
    Reason      NVARCHAR(200) NULL,
    CHECK (EndDate >= StartDate),
    FOREIGN KEY (TenantId, TherapistId) REFERENCES dbo.Therapists (TenantId, Id)
);

CREATE TABLE dbo.Guests
(
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Guests PRIMARY KEY,
    TenantId     INT            NOT NULL CONSTRAINT FK_Guests_Tenants REFERENCES dbo.Tenants (Id),
    FirstName    NVARCHAR(80)   NOT NULL,
    LastName     NVARCHAR(80)   NOT NULL,
    Email        NVARCHAR(254)  NULL,
    Phone        NVARCHAR(30)   NOT NULL,
    DateOfBirth  DATE           NULL,
    Gender       NVARCHAR(30)   NULL,
    Address      NVARCHAR(300)  NULL,
    Preferences  NVARCHAR(1000) NULL,
    Notes        NVARCHAR(2000) NULL,
    DeletedAtUtc DATETIME2(0)   NULL,
    CreatedAtUtc DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Guests_Tenant_Id UNIQUE (TenantId, Id)
);
CREATE UNIQUE INDEX UX_Guests_Email ON dbo.Guests (TenantId, Email) WHERE DeletedAtUtc IS NULL AND Email IS NOT NULL;
CREATE INDEX IX_Guests_Name ON dbo.Guests (TenantId, LastName, FirstName);
CREATE INDEX IX_Guests_Phone ON dbo.Guests (TenantId, Phone);
