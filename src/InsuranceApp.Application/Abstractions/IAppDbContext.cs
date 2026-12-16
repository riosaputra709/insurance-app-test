using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace InsuranceApp.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<InsuranceApplication> Applications { get; }
    DbSet<ApplicationImage> ApplicationImages { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
