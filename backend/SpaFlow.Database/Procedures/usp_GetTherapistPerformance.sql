CREATE OR ALTER PROCEDURE dbo.usp_GetTherapistPerformance @TenantId INT, @From DATE, @To DATE
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CONCAT(t.FirstName, N' ', t.LastName) AS Name,
           SUM(CASE WHEN a.Status = 'Completed' THEN 1 ELSE 0 END) AS Completed,
           SUM(CASE WHEN a.Status = 'Completed' THEN DATEDIFF(MINUTE, a.StartUtc, a.EndUtc) ELSE 0 END) AS Minutes,
           SUM(CASE WHEN a.Status = 'Completed' THEN a.Price ELSE 0 END) AS Value,
           SUM(CASE WHEN a.Status = 'Cancelled' THEN 1 ELSE 0 END) AS Cancelled,
           SUM(CASE WHEN a.Status = 'NoShow' THEN 1 ELSE 0 END) AS NoShow
    FROM dbo.Appointments a
    JOIN dbo.Therapists t ON t.TenantId = a.TenantId AND t.Id = a.TherapistId
    WHERE a.TenantId = @TenantId AND a.BusinessDate BETWEEN @From AND @To
    GROUP BY t.Id, t.FirstName, t.LastName
    ORDER BY Value DESC, Name;
END
