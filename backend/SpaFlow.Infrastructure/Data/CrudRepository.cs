using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Infrastructure.Data;

internal static class SqlErrors
{
    /// <summary>Appointments that still have to happen.</summary>
    public const string Upcoming = "EndUtc > SYSUTCDATETIME() AND Status IN ('Pending', 'Confirmed', 'CheckedIn', 'InProgress')";

    public static AppException Stranded() =>
        new(ErrorKind.Conflict, "resource.has_bookings", "It has upcoming appointments. Move or cancel them first.");

    public static AppException Reference() =>
        new(ErrorKind.Rule, "reference.invalid", "One of the selected items does not exist.");

    /// <summary>Runs a write and turns constraint violations into errors a client can act on.</summary>
    public static async Task<T> Translate<T>(Func<Task<T>> write, string duplicateMessage = "That name or email is already in use.")
    {
        try
        {
            return await write();
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new AppException(ErrorKind.Conflict, "resource.duplicate", duplicateMessage);
        }
        catch (SqlException ex) when (ex.Number == 51020)
        {
            throw Stranded();
        }
        catch (SqlException ex) when (ex.Number == 51000)
        {
            throw new AppException(ErrorKind.Conflict, "resource.busy", "The schedule is busy. Try again.");
        }
        catch (SqlException ex) when (ex.Number is 547 or 50001)
        {
            throw Reference();
        }
    }
}

public abstract class CrudRepository<TRow, TDetail, TInput>(ISqlConnectionFactory connections)
    : ICrudRepository<TRow, TDetail, TInput>
{
    protected ISqlConnectionFactory Connections => connections;

    protected abstract string Table { get; }
    protected abstract string ListProcedure { get; }
    protected abstract string InsertSql { get; }
    protected abstract string UpdateSql { get; }
    /// <summary>The Appointments column that refers to this item.</summary>
    protected abstract string BookingColumn { get; }
    /// <summary>Removes the item's links when it is deleted.</summary>
    protected virtual string UnlinkSql => "";
    /// <summary>The lock that bookings also take for this item.</summary>
    protected abstract string LockKind { get; }
    /// <summary>True when an update takes the item out of use.</summary>
    protected virtual bool Retires(TInput input) => false;

    protected abstract object Parameters(TInput input);

    public async Task<Page<TRow>> List(int tenantId, PageRequest page, CancellationToken ct)
    {
        var number = Math.Max(page.Page, 1);
        var size = Math.Clamp(page.PageSize, 1, 100);

        await using var connection = Connections.Create();
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(
            ListProcedure,
            new
            {
                TenantId = tenantId,
                Search = Sql.Contains(page.Search),
                page.Sort,
                Desc = string.Equals(page.Dir, "desc", StringComparison.OrdinalIgnoreCase),
                Skip = (long)(number - 1) * size,
                Take = size,
            },
            commandType: CommandType.StoredProcedure, commandTimeout: 15, cancellationToken: ct));

        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<TRow>()).AsList();
        return new Page<TRow>(items, number, size, total);
    }

    public abstract Task<TDetail?> Find(int tenantId, int id, CancellationToken ct);

    public Task<int> Create(int tenantId, TInput input, CancellationToken ct) => SqlErrors.Translate(async () =>
    {
        var parameters = new DynamicParameters(Parameters(input));
        parameters.Add("TenantId", tenantId);
        await using var connection = Connections.Create();
        return await connection.ExecuteScalarAsync<int>(
            Sql.Command(InsertSql + " SELECT CAST(SCOPE_IDENTITY() AS INT);", parameters, ct));
    });

    public Task<bool> Update(int tenantId, int id, TInput input, CancellationToken ct) => SqlErrors.Translate(async () =>
    {
        var parameters = new DynamicParameters(Parameters(input));
        parameters.Add("TenantId", tenantId);
        parameters.Add("Id", id);
        parameters.Add("Retiring", Retires(input));
        await using var connection = Connections.Create();
        return await connection.ExecuteScalarAsync<int>(Sql.Command(
            $"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            EXEC dbo.usp_LockResource @TenantId, '{LockKind}', @Id;
            IF @Retiring = 1 AND EXISTS (SELECT 1 FROM dbo.Appointments
                       WHERE TenantId = @TenantId AND {BookingColumn} = @Id AND {SqlErrors.Upcoming})
                THROW 51020, 'Has bookings.', 1;
            {UpdateSql};
            DECLARE @changed INT = @@ROWCOUNT;
            COMMIT;
            SELECT @changed;
            """, parameters, ct)) == 1;
    });

    public async Task<bool> Delete(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = Connections.Create();
        return await SqlErrors.Translate(() => connection.ExecuteScalarAsync<bool>(Sql.Command(
            $"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            EXEC dbo.usp_LockResource @tenantId, '{LockKind}', @id;
            IF EXISTS (SELECT 1 FROM dbo.Appointments
                       WHERE TenantId = @tenantId AND {BookingColumn} = @id AND {SqlErrors.Upcoming})
                THROW 51020, 'Has bookings.', 1;
            UPDATE dbo.{Table} SET DeletedAtUtc = SYSUTCDATETIME()
            WHERE TenantId = @tenantId AND Id = @id AND DeletedAtUtc IS NULL;
            DECLARE @found BIT = @@ROWCOUNT;
            IF @found = 1 BEGIN {UnlinkSql} SET @found = 1; END
            COMMIT;
            SELECT @found;
            """, new { tenantId, id }, ct)));
    }
}
