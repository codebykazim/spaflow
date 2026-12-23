using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SpaFlow.Application.Appointments;
using SpaFlow.Application.Auth;
using SpaFlow.Application.Catalogue;
using SpaFlow.Application.Insights;
using SpaFlow.Application.Sales;
using SpaFlow.Application.Tenants;
using SpaFlow.Application.Users;

namespace SpaFlow.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<TenantService>();
        services.AddScoped<AppointmentService>();
        services.AddScoped<SalesService>();
        services.AddScoped<InsightService>();
        services.AddScoped(typeof(CrudService<,,>));

        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes())
        {
            if (type.BaseType is { IsGenericType: true } parent && parent.GetGenericTypeDefinition() == typeof(AbstractValidator<>))
                services.AddSingleton(typeof(IValidator<>).MakeGenericType(parent.GetGenericArguments()), type);
        }

        return services;
    }
}
