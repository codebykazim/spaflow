CREATE OR ALTER PROCEDURE dbo.usp_AddTimeOff
    @TenantId INT, @TherapistId INT, @StartDate DATE, @EndDate DATE, @Reason NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    -- Same lock as booking, so leave and a new appointment cannot slip past each other.
    EXEC dbo.usp_LockResource @TenantId, 'therapist', @TherapistId;

    IF EXISTS (SELECT 1 FROM dbo.Appointments
               WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND BusinessDate BETWEEN @StartDate AND @EndDate
                 AND Status IN ('Pending', 'Confirmed', 'CheckedIn', 'InProgress'))
        THROW 51020, 'Has bookings.', 1;

    INSERT dbo.TherapistTimeOff (TenantId, TherapistId, StartDate, EndDate, Reason)
    OUTPUT INSERTED.Id VALUES (@TenantId, @TherapistId, @StartDate, @EndDate, @Reason);
    COMMIT;
END
