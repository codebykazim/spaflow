CREATE TABLE dbo.Users
(
    Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    TenantId           INT              NULL CONSTRAINT FK_Users_Tenants REFERENCES dbo.Tenants (Id),
    Email              NVARCHAR(254)    NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordHash       NVARCHAR(200)    NOT NULL,
    FirstName          NVARCHAR(80)     NOT NULL,
    LastName           NVARCHAR(80)     NOT NULL,
    IsActive           BIT              NOT NULL CONSTRAINT DF_Users_Active DEFAULT (1),
    MustChangePassword BIT              NOT NULL CONSTRAINT DF_Users_MustChange DEFAULT (0),
    FailedLoginCount   INT              NOT NULL CONSTRAINT DF_Users_Failed DEFAULT (0),
    LockoutEndUtc      DATETIME2(0)     NULL,
    SecurityStamp      UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Users_Stamp DEFAULT (NEWID()),
    CreatedAtUtc       DATETIME2(0)     NOT NULL CONSTRAINT DF_Users_Created DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc       DATETIME2(0)     NOT NULL CONSTRAINT DF_Users_Updated DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Users_Tenant_Id UNIQUE (TenantId, Id)
);

CREATE TABLE dbo.Roles
(
    Id   INT         NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name VARCHAR(30) NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE
);
INSERT dbo.Roles (Id, Name) VALUES (1, 'SuperAdmin'), (2, 'SpaAdmin'), (3, 'Receptionist'), (4, 'Therapist');

CREATE TABLE dbo.UserRoles
(
    UserId INT NOT NULL CONSTRAINT FK_UserRoles_Users REFERENCES dbo.Users (Id),
    RoleId INT NOT NULL CONSTRAINT FK_UserRoles_Roles REFERENCES dbo.Roles (Id),
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
);

CREATE TABLE dbo.RefreshTokens
(
    Id           BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY,
    UserId       INT              NOT NULL CONSTRAINT FK_RefreshTokens_Users REFERENCES dbo.Users (Id),
    TokenHash    BINARY(32)       NOT NULL CONSTRAINT UQ_RefreshTokens_Hash UNIQUE,
    FamilyId     UNIQUEIDENTIFIER NOT NULL,
    ExpiresAtUtc DATETIME2(0)     NOT NULL,
    RevokedAtUtc DATETIME2(0)     NULL,
    ReplacedById BIGINT           NULL,
    CreatedAtUtc DATETIME2(0)     NOT NULL CONSTRAINT DF_RefreshTokens_Created DEFAULT (SYSUTCDATETIME()),
    INDEX IX_RefreshTokens_User (UserId),
    INDEX IX_RefreshTokens_Family (FamilyId)
);

CREATE TABLE dbo.AuditLogs
(
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
    TenantId      INT           NULL,
    UserId        INT           NULL,
    Action        VARCHAR(60)   NOT NULL,
    EntityType    VARCHAR(40)   NOT NULL,
    EntityId      INT           NULL,
    OccurredAtUtc DATETIME2(0)  NOT NULL CONSTRAINT DF_AuditLogs_Occurred DEFAULT (SYSUTCDATETIME()),
    INDEX IX_AuditLogs_Tenant (TenantId, OccurredAtUtc)
);
