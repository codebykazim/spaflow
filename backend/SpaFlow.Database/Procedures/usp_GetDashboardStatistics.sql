-- @TherapistId limits everything to one therapist's diary and omits spa-wide figures.
CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardStatistics
    @TenantId INT, @TherapistId INT = NULL, @Today DATE, @MonthStart DATE, @Now DATETIME2(0)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @All BIT = CASE WHEN @TherapistId IS NULL THEN 1 ELSE 0 END;

    SELECT
        (SELECT COUNT(*) FROM dbo.Appointments WHERE TenantId = @TenantId AND BusinessDate = @Today
            AND Status NOT IN ('Cancelled', 'NoShow') AND (@TherapistId IS NULL OR TherapistId = @TherapistId)) AS TodayAppointments,
        CASE WHEN @All = 1 THEN (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Payments
            WHERE TenantId = @TenantId AND BusinessDate = @Today) END AS TodayRevenue,
        CASE WHEN @All = 1 THEN (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Payments
            WHERE TenantId = @TenantId AND BusinessDate BETWEEN @MonthStart AND @Today) END AS MonthRevenue,
        CASE WHEN @All = 1 THEN (SELECT COUNT(*) FROM dbo.Guests WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL) END AS TotalGuests,
        CASE WHEN @All = 1 THEN (SELECT COUNT(DISTINCT RoomId) FROM dbo.Appointments WHERE TenantId = @TenantId
            AND Status NOT IN ('Cancelled', 'NoShow', 'Completed') AND StartUtc <= @Now AND EndUtc > @Now) END AS OccupiedRooms,
        CASE WHEN @All = 1 THEN (SELECT COUNT(*) FROM dbo.Rooms WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL
            AND OperationalStatus = 'Active') END AS TotalRooms;
END
