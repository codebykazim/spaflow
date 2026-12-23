-- Money actually received, net of refunds, by the spa's local date.
CREATE OR ALTER PROCEDURE dbo.usp_GetRevenueReport @TenantId INT, @From DATE, @To DATE
AS
BEGIN
    SET NOCOUNT ON;
    SELECT BusinessDate, Method, SUM(Amount) AS Amount
    FROM dbo.Payments
    WHERE TenantId = @TenantId AND BusinessDate BETWEEN @From AND @To
    GROUP BY BusinessDate, Method;
END
