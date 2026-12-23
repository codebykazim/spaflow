using Dapper;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Infrastructure.Data;

public sealed class ServiceRepository(ISqlConnectionFactory connections)
    : CrudRepository<ServiceRow, ServiceDetail, ServiceInput>(connections)
{
    protected override string Table => "Services";
    protected override string LockKind => "service";
    protected override string BookingColumn => "ServiceId";
    protected override string ListProcedure => "dbo.usp_GetServices";
    protected override string UnlinkSql =>
        "DELETE dbo.TherapistServices WHERE ServiceId = @id; DELETE dbo.RoomServices WHERE ServiceId = @id;";

    // A foreign key accepts a soft-deleted row too, but category and room type are never deleted.
    protected override string InsertSql => """
        INSERT dbo.Services (TenantId, CategoryId, RequiredRoomTypeId, Name, Description, DurationMinutes, Price, IsActive)
        VALUES (@TenantId, @CategoryId, @RequiredRoomTypeId, @Name, @Description, @DurationMinutes, @Price, @IsActive);
        """;

    protected override string UpdateSql => """
        UPDATE dbo.Services
        SET CategoryId = @CategoryId, RequiredRoomTypeId = @RequiredRoomTypeId, Name = @Name, Description = @Description,
            DurationMinutes = @DurationMinutes, Price = @Price, IsActive = @IsActive, UpdatedAtUtc = SYSUTCDATETIME()
        WHERE TenantId = @TenantId AND Id = @Id AND DeletedAtUtc IS NULL
        """;

    protected override bool Retires(ServiceInput i) => !i.IsActive;

    protected override object Parameters(ServiceInput i) => new
    {
        i.CategoryId, i.RequiredRoomTypeId, Name = i.Name.Trim(), Description = i.Description?.Trim() ?? "",
        i.DurationMinutes, i.Price, i.IsActive,
    };

    public override async Task<ServiceDetail?> Find(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = Connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT Id, CategoryId, RequiredRoomTypeId, Name, Description, DurationMinutes, Price, IsActive
            FROM dbo.Services WHERE TenantId = @tenantId AND Id = @id AND DeletedAtUtc IS NULL;
            SELECT TherapistId FROM dbo.TherapistServices WHERE TenantId = @tenantId AND ServiceId = @id ORDER BY TherapistId;
            """, new { tenantId, id }, ct));

        var row = await results.ReadSingleOrDefaultAsync<Row>();
        if (row is null) return null;
        var therapists = (await results.ReadAsync<int>()).AsList();
        return new ServiceDetail(row.Id, row.CategoryId, row.RequiredRoomTypeId, row.Name, row.Description,
            row.DurationMinutes, row.Price, row.IsActive, therapists);
    }

    private sealed record Row(int Id, int CategoryId, int RequiredRoomTypeId, string Name, string Description,
        int DurationMinutes, decimal Price, bool IsActive);
}

public sealed class RoomRepository(ISqlConnectionFactory connections)
    : CrudRepository<RoomRow, RoomDetail, RoomInput>(connections)
{
    protected override string Table => "Rooms";
    protected override string LockKind => "room";
    protected override string BookingColumn => "RoomId";
    protected override string ListProcedure => "dbo.usp_GetRooms";
    protected override string UnlinkSql => "DELETE dbo.RoomServices WHERE RoomId = @id;";

    protected override string InsertSql =>
        "INSERT dbo.Rooms (TenantId, Name, RoomTypeId, Capacity) VALUES (@TenantId, @Name, @RoomTypeId, @Capacity);";

    protected override string UpdateSql => """
        UPDATE dbo.Rooms SET Name = @Name, RoomTypeId = @RoomTypeId, Capacity = @Capacity, UpdatedAtUtc = SYSUTCDATETIME()
        WHERE TenantId = @TenantId AND Id = @Id AND DeletedAtUtc IS NULL
        """;

    protected override object Parameters(RoomInput i) => new { Name = i.Name.Trim(), i.RoomTypeId, i.Capacity };

    public override async Task<RoomDetail?> Find(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = Connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT Id, Name, RoomTypeId, Capacity, OperationalStatus AS Status
            FROM dbo.Rooms WHERE TenantId = @tenantId AND Id = @id AND DeletedAtUtc IS NULL;
            SELECT ServiceId FROM dbo.RoomServices WHERE TenantId = @tenantId AND RoomId = @id ORDER BY ServiceId;
            """, new { tenantId, id }, ct));

        var row = await results.ReadSingleOrDefaultAsync<RoomRow>();
        if (row is null) return null;
        var services = (await results.ReadAsync<int>()).AsList();
        return new RoomDetail(row.Id, row.Name, row.RoomTypeId, row.Capacity, row.Status, services);
    }
}

public sealed class TherapistRepository(ISqlConnectionFactory connections)
    : CrudRepository<TherapistRow, TherapistDetail, TherapistInput>(connections)
{
    // A linked login must be a therapist account of the same spa.
    private const string CheckUser = """
        IF @UserId IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM dbo.Users u
            JOIN dbo.UserRoles ur ON ur.UserId = u.Id
            JOIN dbo.Roles r ON r.Id = ur.RoleId
            WHERE u.TenantId = @TenantId AND u.Id = @UserId AND r.Name = 'Therapist')
            THROW 50001, 'Unknown therapist account.', 1;

        """;

    protected override string Table => "Therapists";
    protected override string LockKind => "therapist";
    protected override string BookingColumn => "TherapistId";
    protected override string ListProcedure => "dbo.usp_GetTherapists";
    protected override string UnlinkSql => "DELETE dbo.TherapistServices WHERE TherapistId = @id;";

    protected override string InsertSql => CheckUser + """
        INSERT dbo.Therapists (TenantId, UserId, FirstName, LastName, Email, Phone, Bio, IsActive)
        VALUES (@TenantId, @UserId, @FirstName, @LastName, @Email, @Phone, @Bio, @IsActive);
        """;

    protected override string UpdateSql => CheckUser + """
        UPDATE dbo.Therapists
        SET UserId = @UserId, FirstName = @FirstName, LastName = @LastName, Email = @Email, Phone = @Phone, Bio = @Bio,
            IsActive = @IsActive, UpdatedAtUtc = SYSUTCDATETIME()
        WHERE TenantId = @TenantId AND Id = @Id AND DeletedAtUtc IS NULL
        """;

    protected override bool Retires(TherapistInput i) => !i.IsActive;

    protected override object Parameters(TherapistInput i) => new
    {
        i.UserId, FirstName = i.FirstName.Trim(), LastName = i.LastName.Trim(), Email = Text.Optional(i.Email),
        Phone = i.Phone.Trim(), Bio = Text.Optional(i.Bio), i.IsActive,
    };

    public override async Task<TherapistDetail?> Find(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = Connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT Id, UserId, FirstName, LastName, Email, Phone, Bio, IsActive
            FROM dbo.Therapists WHERE TenantId = @tenantId AND Id = @id AND DeletedAtUtc IS NULL;
            SELECT ServiceId FROM dbo.TherapistServices WHERE TenantId = @tenantId AND TherapistId = @id ORDER BY ServiceId;
            """, new { tenantId, id }, ct));

        var row = await results.ReadSingleOrDefaultAsync<Row>();
        if (row is null) return null;
        var services = (await results.ReadAsync<int>()).AsList();
        return new TherapistDetail(row.Id, row.UserId, row.FirstName, row.LastName, row.Email, row.Phone, row.Bio,
            row.IsActive, services);
    }

    private sealed record Row(int Id, int? UserId, string FirstName, string LastName, string? Email, string Phone,
        string? Bio, bool IsActive);
}

public sealed class GuestRepository(ISqlConnectionFactory connections)
    : CrudRepository<GuestRow, GuestDetail, GuestInput>(connections)
{
    protected override string Table => "Guests";
    protected override string LockKind => "guest";
    protected override string BookingColumn => "GuestId";
    protected override string ListProcedure => "dbo.usp_GetGuests";

    protected override string InsertSql => """
        INSERT dbo.Guests (TenantId, FirstName, LastName, Email, Phone, DateOfBirth, Gender, Address, Preferences, Notes)
        VALUES (@TenantId, @FirstName, @LastName, @Email, @Phone, @DateOfBirth, @Gender, @Address, @Preferences, @Notes);
        """;

    protected override string UpdateSql => """
        UPDATE dbo.Guests
        SET FirstName = @FirstName, LastName = @LastName, Email = @Email, Phone = @Phone, DateOfBirth = @DateOfBirth,
            Gender = @Gender, Address = @Address, Preferences = @Preferences, Notes = @Notes, UpdatedAtUtc = SYSUTCDATETIME()
        WHERE TenantId = @TenantId AND Id = @Id AND DeletedAtUtc IS NULL
        """;

    protected override object Parameters(GuestInput i) => new
    {
        FirstName = i.FirstName.Trim(), LastName = i.LastName.Trim(), Email = Text.Optional(i.Email), Phone = i.Phone.Trim(),
        DateOfBirth = i.DateOfBirth?.ToDateTime(TimeOnly.MinValue), Gender = Text.Optional(i.Gender),
        Address = Text.Optional(i.Address), Preferences = Text.Optional(i.Preferences), Notes = Text.Optional(i.Notes),
    };

    public override async Task<GuestDetail?> Find(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = Connections.Create();
        return await connection.QuerySingleOrDefaultAsync<GuestDetail>(Sql.Command(
            """
            SELECT Id, FirstName, LastName, Email, Phone, DateOfBirth, Gender, Address, Preferences, Notes
            FROM dbo.Guests WHERE TenantId = @tenantId AND Id = @id AND DeletedAtUtc IS NULL
            """, new { tenantId, id }, ct));
    }
}

internal static class Text
{
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
