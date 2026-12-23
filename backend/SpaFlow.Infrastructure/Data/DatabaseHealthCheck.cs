using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SpaFlow.Infrastructure.Data;

public sealed class DatabaseHealthCheck(ISqlConnectionFactory connections) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = connections.Create();
        await connection.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT 1", commandTimeout: 5, cancellationToken: cancellationToken));
        return HealthCheckResult.Healthy();
    }
}
