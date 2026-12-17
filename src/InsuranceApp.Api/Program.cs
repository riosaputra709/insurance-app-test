using InsuranceApp.Api.Extensions;
using InsuranceApp.Application;
using InsuranceApp.Infrastructure;
using InsuranceApp.Infrastructure.Persistence;
using InsuranceApp.Infrastructure.Security;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddJwtAuthentication()
    .AddAuthRateLimiting(builder.Configuration)
    .AddSwaggerDocs();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.Configure<ApiBehaviorOptions>(o =>
{
    // ProblemDetails "type" and "title" for status codes MVC does not map by default.
    o.ClientErrorMapping[StatusCodes.Status413PayloadTooLarge] = new ClientErrorData
        { Title = "Payload Too Large", Link = "https://tools.ietf.org/html/rfc9110#section-15.5.14" };
    o.ClientErrorMapping[StatusCodes.Status429TooManyRequests] = new ClientErrorData
        { Title = "Too Many Requests", Link = "https://tools.ietf.org/html/rfc6585#section-4" };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

var app = builder.Build();

// Validate JWT settings before any other startup work (fail fast on a missing or short key).
_ = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;

await DatabaseInitializer.InitializeAsync(app.Services);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.DocumentTitle = "Insurance Application API");
}

app.UseDefaultFiles();
app.UseStaticFiles(); // dashboard in wwwroot

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program; // for WebApplicationFactory in integration tests
