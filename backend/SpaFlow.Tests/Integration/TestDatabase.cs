using Microsoft.Data.SqlClient;
using SpaFlow.Database;

namespace SpaFlow.Tests.Integration;

/// <summary>A throwaway database built from the real migration scripts.</summary>
public sealed class TestDatabase : IAsyncLifetime
{
    // Point SPAFLOW_TEST_SQL at a server (without a database name) to override the local default.
    private static readonly string Server = Environment.GetEnvironmentVariable("SPAFLOW_TEST_SQL")
        ?? "Server=localhost;Integrated Security=True;TrustServerCertificate=True";

    private readonly string _name = $"SpaFlow_Test_{Guid.NewGuid():N}";

    public string ConnectionString => new SqlConnectionStringBuilder(Server) { InitialCatalog = _name }.ConnectionString;

    public async Task InitializeAsync()
    {
        DatabaseMigrator.Migrate(ConnectionString);
        // Grow the data file now. Growing during a request can outlast its timeout on a busy disk.
        await OnServer($"ALTER DATABASE [{_name}] MODIFY FILE (NAME = [{_name}], SIZE = 72MB);");
    }

    public Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        return OnServer($"ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_name}];");
    }

    // _name is generated above and never comes from input; identifiers cannot be parameterized.
    private static async Task OnServer(string sql)
    {
        await using var connection = new SqlConnection(
            new SqlConnectionStringBuilder(Server) { InitialCatalog = "master" }.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync();
    }
}
