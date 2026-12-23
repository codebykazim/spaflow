using System.Reflection;
using DbUp;
using DbUp.Engine;
using DbUp.Helpers;

namespace SpaFlow.Database;

public static class DatabaseMigrator
{
    /// <summary>Creates the database if needed, applies new migrations, then refreshes procedures.</summary>
    public static void Migrate(string connectionString)
    {
        EnsureDatabase.For.SqlDatabase(connectionString);

        // Migrations run once and are recorded in dbo.SchemaVersions.
        Run(DeployChanges.To.SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(Assembly.GetExecutingAssembly(), name => name.Contains(".Migrations."))
            .WithTransactionPerScript()
            .LogToConsole()
            .Build()
            .PerformUpgrade());

        // Procedures use CREATE OR ALTER and are re-applied every time.
        Run(DeployChanges.To.SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(Assembly.GetExecutingAssembly(), name => name.Contains(".Procedures."))
            .JournalTo(new NullJournal())
            .WithTransactionPerScript()
            .LogToConsole()
            .Build()
            .PerformUpgrade());
    }

    private static void Run(DatabaseUpgradeResult result)
    {
        if (!result.Successful)
            throw new InvalidOperationException($"Database upgrade failed at '{result.ErrorScript?.Name}'.", result.Error);
    }
}
