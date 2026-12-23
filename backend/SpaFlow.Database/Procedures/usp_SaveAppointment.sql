-- The only code that writes appointment times. @Id NULL creates; otherwise reschedules.
CREATE OR ALTER PROCEDURE dbo.usp_SaveAppointment
    @TenantId INT, @Id INT, @RowVer BINARY(8), @UserId INT,
    @GuestId INT, @ServiceId INT, @TherapistId INT, @RoomId INT,
    @Date DATE, @DayOfWeek TINYINT, @StartTime TIME(0), @EndTime TIME(0),
    @StartUtc DATETIME2(0), @EndUtc DATETIME2(0), @Price DECIMAL(12,2), @Notes NVARCHAR(1000)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    -- Always in this order, so two bookings cannot deadlock each other. Changes to these items take the same lock.
    EXEC dbo.usp_LockResource @TenantId, 'room', @RoomId;
    EXEC dbo.usp_LockResource @TenantId, 'therapist', @TherapistId;
    EXEC dbo.usp_LockResource @TenantId, 'service', @ServiceId;
    EXEC dbo.usp_LockResource @TenantId, 'guest', @GuestId;

    IF NOT EXISTS (SELECT 1 FROM dbo.Guests WHERE TenantId = @TenantId AND Id = @GuestId AND DeletedAtUtc IS NULL)
        THROW 51001, 'Unknown guest.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE TenantId = @TenantId AND Id = @ServiceId AND IsActive = 1 AND DeletedAtUtc IS NULL)
        THROW 51002, 'Service unavailable.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Therapists WHERE TenantId = @TenantId AND Id = @TherapistId AND IsActive = 1 AND DeletedAtUtc IS NULL)
        THROW 51003, 'Therapist unavailable.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.TherapistServices WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND ServiceId = @ServiceId)
        THROW 51004, 'Therapist not qualified.', 1;
    IF NOT EXISTS (
        SELECT 1 FROM dbo.Rooms r
        JOIN dbo.Services s ON s.TenantId = r.TenantId AND s.Id = @ServiceId AND s.RequiredRoomTypeId = r.RoomTypeId
        JOIN dbo.RoomServices rs ON rs.TenantId = r.TenantId AND rs.RoomId = r.Id AND rs.ServiceId = s.Id
        WHERE r.TenantId = @TenantId AND r.Id = @RoomId AND r.OperationalStatus = 'Active' AND r.DeletedAtUtc IS NULL)
        THROW 51005, 'Room unsuitable.', 1;
    IF EXISTS (SELECT 1 FROM dbo.TherapistTimeOff
               WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND @Date BETWEEN StartDate AND EndDate)
        THROW 51006, 'Therapist is off.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.TherapistSchedules
                   WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND DayOfWeek = @DayOfWeek
                     AND StartTime <= @StartTime AND EndTime >= @EndTime)
        THROW 51007, 'Outside working hours.', 1;
    IF EXISTS (SELECT 1 FROM dbo.TherapistBreaks
               WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND DayOfWeek = @DayOfWeek
                 AND StartTime < @EndTime AND EndTime > @StartTime)
        THROW 51008, 'During a break.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Appointments
               WHERE TenantId = @TenantId AND TherapistId = @TherapistId AND Status NOT IN ('Cancelled', 'NoShow')
                 AND StartUtc < @EndUtc AND EndUtc > @StartUtc AND (@Id IS NULL OR Id <> @Id))
        THROW 51009, 'Therapist is booked.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Appointments
               WHERE TenantId = @TenantId AND RoomId = @RoomId AND Status NOT IN ('Cancelled', 'NoShow')
                 AND StartUtc < @EndUtc AND EndUtc > @StartUtc AND (@Id IS NULL OR Id <> @Id))
        THROW 51010, 'Room is booked.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT dbo.Appointments (TenantId, GuestId, ServiceId, TherapistId, RoomId, BusinessDate, StartUtc, EndUtc, Price, Notes, CreatedByUserId)
        VALUES (@TenantId, @GuestId, @ServiceId, @TherapistId, @RoomId, @Date, @StartUtc, @EndUtc, @Price, @Notes, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.Appointments
        SET TherapistId = @TherapistId, RoomId = @RoomId, BusinessDate = @Date, StartUtc = @StartUtc, EndUtc = @EndUtc,
            UpdatedAtUtc = SYSUTCDATETIME()
        WHERE TenantId = @TenantId AND Id = @Id AND RowVer = @RowVer AND Status IN ('Pending', 'Confirmed');
        IF @@ROWCOUNT = 0 THROW 51012, 'Changed by someone else.', 1;
    END

    COMMIT;
    SELECT @Id;
END
