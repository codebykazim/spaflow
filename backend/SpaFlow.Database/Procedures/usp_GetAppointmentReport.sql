CREATE OR ALTER PROCEDURE dbo.usp_GetAppointmentReport @TenantId INT, @From DATE, @To DATE
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(*) AS Total,
           ISNULL(SUM(CASE WHEN Status = 'Completed' THEN 1 ELSE 0 END), 0) AS Completed,
           ISNULL(SUM(CASE WHEN Status = 'Cancelled' THEN 1 ELSE 0 END), 0) AS Cancelled,
           ISNULL(SUM(CASE WHEN Status = 'NoShow' THEN 1 ELSE 0 END), 0) AS NoShow
    FROM dbo.Appointments
    WHERE TenantId = @TenantId AND BusinessDate BETWEEN @From AND @To;

    SELECT TOP (10) s.Name, COUNT(*) AS Bookings
    FROM dbo.Appointments a
    JOIN dbo.Services s ON s.TenantId = a.TenantId AND s.Id = a.ServiceId
    WHERE a.TenantId = @TenantId AND a.BusinessDate BETWEEN @From AND @To AND a.Status NOT IN ('Cancelled', 'NoShow')
    GROUP BY s.Id, s.Name
    ORDER BY COUNT(*) DESC, s.Name;
END
