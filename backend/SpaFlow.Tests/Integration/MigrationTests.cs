using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Database;

namespace SpaFlow.Tests.Integration;

public class MigrationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Running_migrations_again_applies_nothing_twice()
    {
        DatabaseMigrator.Migrate(database.ConnectionString);

        await using var connection = new SqlConnection(database.ConnectionString);
        var duplicates = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) - COUNT(DISTINCT ScriptName) FROM dbo.SchemaVersions");
        var tenants = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Tenants");

        Assert.Equal(0, duplicates);
        Assert.Equal(0, tenants);
    }
}
