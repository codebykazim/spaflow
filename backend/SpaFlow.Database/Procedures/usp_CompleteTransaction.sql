CREATE OR ALTER PROCEDURE dbo.usp_CompleteTransaction
    @TenantId INT, @Id INT, @Key VARCHAR(64), @Method VARCHAR(10), @Amount DECIMAL(12,2),
    @UserId INT, @Today DATE, @Now DATETIME2(0)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    EXEC dbo.usp_LockResource @TenantId, 'sale', @Id;

    DECLARE @Status VARCHAR(10), @Total DECIMAL(12,2), @UsedKey VARCHAR(64), @GuestId INT;
    SELECT @Status = Status, @Total = Total, @UsedKey = IdempotencyKey, @GuestId = GuestId
    FROM dbo.Transactions WHERE TenantId = @TenantId AND Id = @Id;

    IF @Status IS NULL THROW 52000, 'Not found.', 1;
    -- A repeat of the request that already succeeded changes nothing.
    IF @Status = 'Paid' AND @UsedKey = @Key BEGIN COMMIT; RETURN; END
    IF @Status <> 'Pending' THROW 52001, 'Not pending.', 1;
    IF @Amount <> @Total THROW 52002, 'Wrong amount.', 1;

    -- One guest's sales are paid one at a time, so appointments and sessions cannot be spent twice.
    IF @GuestId IS NOT NULL EXEC dbo.usp_LockResource @TenantId, 'guest', @GuestId;

    IF EXISTS (SELECT 1 FROM dbo.TransactionItems i
               JOIN dbo.TransactionItems o ON o.TenantId = i.TenantId AND o.AppointmentId = i.AppointmentId AND o.TransactionId <> i.TransactionId
               JOIN dbo.Transactions t ON t.TenantId = o.TenantId AND t.Id = o.TransactionId AND t.Status = 'Paid'
               WHERE i.TenantId = @TenantId AND i.TransactionId = @Id)
        THROW 52003, 'Already billed.', 1;
    IF EXISTS (SELECT 1 FROM dbo.TransactionItems i
               JOIN dbo.Appointments a ON a.TenantId = i.TenantId AND a.Id = i.AppointmentId
               WHERE i.TenantId = @TenantId AND i.TransactionId = @Id AND a.Status IN ('Cancelled', 'NoShow'))
        THROW 52004, 'Appointment not billable.', 1;
    IF EXISTS (SELECT 1 FROM dbo.TransactionItems i
               JOIN dbo.GuestMemberships m ON m.TenantId = i.TenantId AND m.Id = i.MembershipId
               WHERE i.TenantId = @TenantId AND i.TransactionId = @Id AND (m.Status <> 'Active' OR m.EndDate < @Today))
        THROW 52005, 'Membership no longer applies.', 1;

    DECLARE @Use TABLE (PurchaseId INT PRIMARY KEY, Sessions INT);
    INSERT @Use SELECT PackagePurchaseId, COUNT(*) FROM dbo.TransactionItems
    WHERE TenantId = @TenantId AND TransactionId = @Id AND PackagePurchaseId IS NOT NULL GROUP BY PackagePurchaseId;

    IF @@ROWCOUNT > 0
    BEGIN
        DECLARE @Expected INT = (SELECT COUNT(*) FROM @Use);
        UPDATE p SET SessionsUsed = p.SessionsUsed + u.Sessions
        FROM dbo.PackagePurchases p JOIN @Use u ON u.PurchaseId = p.Id
        WHERE p.TenantId = @TenantId AND p.GuestId = @GuestId AND p.VoidedAtUtc IS NULL AND p.ExpiresOn >= @Today
          AND p.SessionsUsed + u.Sessions <= p.SessionsTotal;
        IF @@ROWCOUNT <> @Expected THROW 52006, 'No sessions left.', 1;

        INSERT dbo.PackageUsage (TenantId, PackagePurchaseId, AppointmentId, TransactionId, UsedAtUtc)
        SELECT TenantId, PackagePurchaseId, AppointmentId, TransactionId, @Now FROM dbo.TransactionItems
        WHERE TenantId = @TenantId AND TransactionId = @Id AND PackagePurchaseId IS NOT NULL;
    END

    INSERT dbo.PackagePurchases (TenantId, GuestId, PackageId, TransactionId, SessionsTotal, ExpiresOn)
    SELECT @TenantId, @GuestId, p.Id, @Id, p.SessionCount, DATEADD(DAY, p.ValidityDays - 1, @Today)
    FROM dbo.TransactionItems i JOIN dbo.Packages p ON p.TenantId = i.TenantId AND p.Id = i.PackageId
    WHERE i.TenantId = @TenantId AND i.TransactionId = @Id AND i.ItemType = 'Package';

    -- A new membership starts when the current one ends.
    INSERT dbo.GuestMemberships (TenantId, GuestId, PlanId, TransactionId, StartDate, EndDate, DiscountRate)
    SELECT @TenantId, @GuestId, p.Id, @Id, s.StartDate, DATEADD(DAY, p.DurationDays - 1, s.StartDate), p.ServiceDiscountRate
    FROM dbo.TransactionItems i
    JOIN dbo.MembershipPlans p ON p.TenantId = i.TenantId AND p.Id = i.PlanId
    CROSS APPLY (SELECT ISNULL((SELECT DATEADD(DAY, 1, MAX(EndDate)) FROM dbo.GuestMemberships
                                WHERE TenantId = @TenantId AND GuestId = @GuestId AND Status = 'Active' AND EndDate >= @Today),
                               @Today) AS StartDate) s
    WHERE i.TenantId = @TenantId AND i.TransactionId = @Id AND i.ItemType = 'Membership';

    INSERT dbo.Payments (TenantId, TransactionId, Method, Amount, BusinessDate, PaidAtUtc, ReceivedByUserId)
    VALUES (@TenantId, @Id, @Method, @Amount, @Today, @Now, @UserId);
    UPDATE dbo.Transactions SET Status = 'Paid', PaidAtUtc = @Now, BusinessDate = @Today, IdempotencyKey = @Key
    WHERE TenantId = @TenantId AND Id = @Id;
    COMMIT;
END
