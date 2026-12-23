CREATE OR ALTER PROCEDURE dbo.usp_GetGuests
    @TenantId INT, @Search NVARCHAR(300) = NULL, @Sort VARCHAR(20) = NULL, @Desc BIT = 0, @Skip BIGINT = 0, @Take INT = 20
AS
BEGIN
    SET NOCOUNT ON;

    SELECT COUNT(*) FROM dbo.Guests
    WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL AND (@Search IS NULL OR CONCAT(FirstName, N' ', LastName) LIKE @Search OR Phone LIKE @Search OR Email LIKE @Search);

    SELECT Id, FirstName, LastName, Email, Phone
    FROM dbo.Guests
    WHERE TenantId = @TenantId AND DeletedAtUtc IS NULL AND (@Search IS NULL OR CONCAT(FirstName, N' ', LastName) LIKE @Search OR Phone LIKE @Search OR Email LIKE @Search)
    ORDER BY
        CASE WHEN @Desc = 0 THEN CASE WHEN @Sort = 'email' THEN CAST(Email AS SQL_VARIANT) ELSE CAST(LastName AS SQL_VARIANT) END END,
        CASE WHEN @Desc = 1 THEN CASE WHEN @Sort = 'email' THEN CAST(Email AS SQL_VARIANT) ELSE CAST(LastName AS SQL_VARIANT) END END DESC,
        Id
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END
