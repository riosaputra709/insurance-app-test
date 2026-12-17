using InsuranceApp.Domain.Entities;
using Microsoft.AspNetCore.Authorization;

namespace InsuranceApp.Api.Extensions;

/// <summary>
/// Dashboard access rule. The specification asks for two things at once:
/// the dashboard is open without login (section 5), and a newly registered user gets 403
/// on /api/dashboard/summary (section 1.1). So:
/// - no token (anonymous visitor): allowed, this is the public dashboard;
/// - signed in as Admin: allowed;
/// - signed in with any other role: 403.
/// </summary>
public sealed class DashboardAccessRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "DashboardAccess";
}

public sealed class DashboardAccessHandler : AuthorizationHandler<DashboardAccessRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, DashboardAccessRequirement requirement)
    {
        var user = context.User;
        var isAnonymous = user.Identity?.IsAuthenticated != true;

        if (isAnonymous || user.IsInRole(Roles.Admin))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
