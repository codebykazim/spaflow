CREATE TABLE dbo.Appointments
(
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Appointments PRIMARY KEY,
    TenantId        INT            NOT NULL CONSTRAINT FK_Appointments_Tenants REFERENCES dbo.Tenants (Id),
    GuestId         INT            NOT NULL,
    ServiceId       INT            NOT NULL,
    TherapistId     INT            NOT NULL,
    RoomId          INT            NOT NULL,
    BusinessDate    DATE           NOT NULL,
    StartUtc        DATETIME2(0)   NOT NULL,
    EndUtc          DATETIME2(0)   NOT NULL,
    Status          VARCHAR(20)    NOT NULL DEFAULT ('Pending'),
    Price           DECIMAL(12,2)  NOT NULL,
    Notes           NVARCHAR(1000) NULL,
    CancelReason    NVARCHAR(300)  NULL,
    CancelledAtUtc  DATETIME2(0)   NULL,
    CheckedInAtUtc  DATETIME2(0)   NULL,
    CompletedAtUtc  DATETIME2(0)   NULL,
    CreatedByUserId INT            NOT NULL,
    CreatedAtUtc    DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc    DATETIME2(0)   NOT NULL DEFAULT (SYSUTCDATETIME()),
    RowVer          ROWVERSION     NOT NULL,
    CONSTRAINT UQ_Appointments_Tenant_Id UNIQUE (TenantId, Id),
    CONSTRAINT CK_Appointments_Times CHECK (EndUtc > StartUtc),
    CONSTRAINT CK_Appointments_Status CHECK (Status IN ('Pending','Confirmed','CheckedIn','InProgress','Completed','Cancelled','NoShow')),
    FOREIGN KEY (TenantId, GuestId) REFERENCES dbo.Guests (TenantId, Id),
    FOREIGN KEY (TenantId, ServiceId) REFERENCES dbo.Services (TenantId, Id),
    FOREIGN KEY (TenantId, TherapistId) REFERENCES dbo.Therapists (TenantId, Id),
    FOREIGN KEY (TenantId, RoomId) REFERENCES dbo.Rooms (TenantId, Id),
    FOREIGN KEY (TenantId, CreatedByUserId) REFERENCES dbo.Users (TenantId, Id)
);
CREATE INDEX IX_Appointments_Therapist ON dbo.Appointments (TenantId, TherapistId, StartUtc) INCLUDE (EndUtc, Status);
CREATE INDEX IX_Appointments_Room ON dbo.Appointments (TenantId, RoomId, StartUtc) INCLUDE (EndUtc, Status);
CREATE INDEX IX_Appointments_Date ON dbo.Appointments (TenantId, BusinessDate, Status);
CREATE INDEX IX_Appointments_Guest ON dbo.Appointments (TenantId, GuestId, StartUtc DESC);
