using FluentValidation;
using InsuranceApp.Application.Applications;
using InsuranceApp.Application.Auth;
using InsuranceApp.Application.Dashboard;
using InsuranceApp.Application.Images;
using Microsoft.Extensions.DependencyInjection;

namespace InsuranceApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IApplicationService, ApplicationService>();
        services.AddScoped<IImageService, ImageService>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
