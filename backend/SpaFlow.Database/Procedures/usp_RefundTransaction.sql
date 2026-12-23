CREATE OR ALTER PROCEDURE dbo.usp_RefundTransaction
    @TenantId INT, @Id INT, @UserId INT, @Today DATE, @Now DATETIME2(0)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    EXEC dbo.usp_LockResource @TenantId, 'sale', @Id;

    DECLARE @Status VARCHAR(10), @GuestId INT;
    SELECT @Status = Status, @GuestId = GuestId FROM dbo.Transactions WHERE TenantId = @TenantId AND Id = @Id;
    IF @Status IS NULL THROW 52000, 'Not found.', 1;
    IF @Status <> 'Paid' THROW 52007, 'Not paid.', 1;
    IF @GuestId IS NOT NULL EXEC dbo.usp_LockResource @TenantId, 'guest', @GuestId;

    IF EXISTS (SELECT 1 FROM dbo.PackagePurchases WHERE TenantId = @TenantId AND TransactionId = @Id AND SessionsUsed > 0)
        THROW 52008, 'Sessions used.', 1;

    UPDATE p SET SessionsUsed = p.SessionsUsed - u.Sessions
    FROM dbo.PackagePurchases p
    JOIN (SELECT PackagePurchaseId, COUNT(*) AS Sessions FROM dbo.PackageUsage
          WHERE TenantId = @TenantId AND TransactionId = @Id AND ReversedAtUtc IS NULL GROUP BY PackagePurchaseId) u
      ON u.PackagePurchaseId = p.Id
    WHERE p.TenantId = @TenantId;
    UPDATE dbo.PackageUsage SET ReversedAtUtc = @Now WHERE TenantId = @TenantId AND TransactionId = @Id AND ReversedAtUtc IS NULL;
    UPDATE dbo.PackagePurchases SET VoidedAtUtc = @Now WHERE TenantId = @TenantId AND TransactionId = @Id;
    UPDATE dbo.GuestMemberships SET Status = 'Cancelled' WHERE TenantId = @TenantId AND TransactionId = @Id;

    INSERT dbo.Payments (TenantId, TransactionId, Method, Amount, BusinessDate, PaidAtUtc, ReceivedByUserId)
    SELECT TenantId, TransactionId, Method, -Amount, @Today, @Now, @UserId
    FROM dbo.Payments WHERE TenantId = @TenantId AND TransactionId = @Id AND Amount >= 0;
    UPDATE dbo.Transactions SET Status = 'Refunded' WHERE TenantId = @TenantId AND Id = @Id;
    COMMIT;
END
