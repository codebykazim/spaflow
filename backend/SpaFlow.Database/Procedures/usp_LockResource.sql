-- Holds an exclusive lock until the caller's transaction ends.
CREATE OR ALTER PROCEDURE dbo.usp_LockResource @TenantId INT, @Kind VARCHAR(10), @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @name NVARCHAR(255) = CONCAT(N'booking:', @TenantId, N':', @Kind, N':', @Id), @result INT;
    EXEC @result = sp_getapplock @Resource = @name, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;
    IF @result < 0 THROW 51000, 'The schedule is busy.', 1;
END
