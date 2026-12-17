using System.Security.Claims;
using InsuranceApp.Api.Extensions;
using InsuranceApp.Application.Dashboard;
using InsuranceApp.Domain.Entities;
using InsuranceApp.Domain.Enums;
using InsuranceApp.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace InsuranceApp.UnitTests.Dashboard;

public class DashboardServiceTests : IDisposable
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Summary_with_no_applications_is_all_zero()
    {
        var summary = await new DashboardService(_db).GetSummaryAsync();

        summary.ShouldBe(new DashboardSummary(0, 0, 0, 0, 0));
    }

    [Fact]
    public async Task Summary_counts_total_and_each_status()
    {
        var now = DateTime.UtcNow;
        InsuranceApplication New(int i) => new($"APP-{i}", "C", "P", 1m, now);

        var apps = Enumerable.Range(1, 6).Select(New).ToList();
        apps[1].Update("APP-2", "C", "P", 1m, ApplicationStatus.Underwriting, now);
        apps[2].Update("APP-3", "C", "P", 1m, ApplicationStatus.Underwriting, now);
        apps[2].Update("APP-3", "C", "P", 1m, ApplicationStatus.Approved, now);
        apps[3].Update("APP-4", "C", "P", 1m, ApplicationStatus.Rejected, now);
        _db.Applications.AddRange(apps);
        await _db.SaveChangesAsync();

        var summary = await new DashboardService(_db).GetSummaryAsync();

        summary.ShouldBe(new DashboardSummary(Total: 6, Submitted: 3, Underwriting: 1, Approved: 1, Rejected: 1));
    }
}

public class DashboardAccessHandlerTests
{
    private static async Task<bool> IsAllowed(ClaimsPrincipal user)
    {
        var requirement = new DashboardAccessRequirement();
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);
        await new DashboardAccessHandler().HandleAsync(context);
        return context.HasSucceeded;
    }

    private static ClaimsPrincipal SignedIn(string role) =>
        new(new ClaimsIdentity([new Claim("role", role)], authenticationType: "Bearer", nameType: "unique_name", roleType: "role"));

    [Fact]
    public async Task Anonymous_visitor_is_allowed() => (await IsAllowed(new ClaimsPrincipal(new ClaimsIdentity()))).ShouldBeTrue();

    [Fact]
    public async Task Admin_is_allowed() => (await IsAllowed(SignedIn(Roles.Admin))).ShouldBeTrue();

    [Fact]
    public async Task Regular_user_is_denied() => (await IsAllowed(SignedIn(Roles.User))).ShouldBeFalse();
}
