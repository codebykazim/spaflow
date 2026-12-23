using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaFlow.Application.Abstractions;
using SpaFlow.Infrastructure.Data;

namespace SpaFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        TypeHandlers.Register();
        services.AddSingleton<ISqlConnectionFactory>(provider =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("SpaFlow");
            return string.IsNullOrWhiteSpace(connectionString)
                ? throw new InvalidOperationException("Connection string 'SpaFlow' is not configured.")
                : new SqlConnectionFactory(connectionString);
        });

        services.AddScoped<AuthRepository>();
        services.AddScoped<IAuthRepository>(p => p.GetRequiredService<AuthRepository>());
        services.AddScoped<IAuditLog>(p => p.GetRequiredService<AuthRepository>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ICrudRepository<ServiceRow, ServiceDetail, ServiceInput>, ServiceRepository>();
        services.AddScoped<ICrudRepository<RoomRow, RoomDetail, RoomInput>, RoomRepository>();
        services.AddScoped<ICrudRepository<TherapistRow, TherapistDetail, TherapistInput>, TherapistRepository>();
        services.AddScoped<ICrudRepository<GuestRow, GuestDetail, GuestInput>, GuestRepository>();
        services.AddScoped<ICatalogueRepository, CatalogueRepository>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IMoneyRepository, MoneyRepository>();
        services.AddScoped<IInsightRepository, InsightRepository>();

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
        return services;
    }
}
