using InsuranceApp.Application.Abstractions;
using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InsuranceApp.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies migrations when Database:MigrateOnStartup is true, then creates the admin user
    /// from Seed:AdminUsername / Seed:AdminPassword when both are set and the user does not exist.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var config = sp.GetRequiredService<IConfiguration>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        var db = sp.GetRequiredService<AppDbContext>();

        if (config.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await db.Database.MigrateAsync(ct);
            logger.LogInformation("Database migrations applied");
        }

        var username = config["Seed:AdminUsername"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return;

        var normalized = User.Normalize(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized, ct))
            return;

        var hasher = sp.GetRequiredService<IPasswordHasher>();
        var clock = sp.GetRequiredService<TimeProvider>();
        db.Users.Add(new User(username, hasher.Hash(password), Roles.Admin, clock.GetUtcNow().UtcDateTime));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin user {Username} created", username);
    }
}
