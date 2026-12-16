using System.Reflection;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.Filters;

namespace InsuranceApp.Api.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocs(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Insurance Application API",
                Version = "v1",
                Description = "Manage insurance applications and their supporting images."
            });

            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the access token from /api/auth/login (without the 'Bearer ' prefix)."
            });

            // Adds the lock icon and 401/403 only on endpoints with [Authorize].
            c.OperationFilter<SecurityRequirementsOperationFilter>(true, "Bearer");

            c.ExampleFilters();

            var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xml)) c.IncludeXmlComments(xml);
        });
        services.AddSwaggerExamplesFromAssemblyOf<Program>();
        return services;
    }
}
