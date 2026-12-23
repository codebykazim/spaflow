CREATE OR ALTER PROCEDURE dbo.usp_GetServices
    @TenantId INT, @Search NVARCHAR(300) = NULL, @Sort VARCHAR(20) = NULL, @Desc BIT = 0, @Skip BIGINT = 0, @Take INT = 20
AS
BEGIN
    SET NOCOUNT ON;

    SELECT COUNT(*) FROM dbo.Services
    WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL AND (@Search IS NULL OR Name LIKE @Search);

    SELECT Id, Name, CategoryId, RequiredRoomTypeId, DurationMinutes, Price, IsActive
    FROM dbo.Services
    WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL AND (@Search IS NULL OR Name LIKE @Search)
    ORDER BY
        CASE WHEN @Desc = 0 THEN CASE WHEN @Sort = 'price' THEN CAST(Price AS SQL_VARIANT) ELSE CAST(Name AS SQL_VARIANT) END END,
        CASE WHEN @Desc = 1 THEN CASE WHEN @Sort = 'price' THEN CAST(Price AS SQL_VARIANT) ELSE CAST(Name AS SQL_VARIANT) END END DESC,
        Id
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END
