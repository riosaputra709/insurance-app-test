using InsuranceApp.Api.Extensions;
using InsuranceApp.Application.Applications;
using InsuranceApp.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsuranceApp.Api.Controllers;

/// <summary>
/// Read-only data for the dashboard page. Open to anonymous visitors and to admins;
/// signed-in users with another role get 403 (see <see cref="DashboardAccessRequirement"/>).
/// </summary>
[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = DashboardAccessRequirement.PolicyName)]
[Produces("application/json")]
[Tags("Dashboard")]
public sealed class DashboardController(IDashboardService dashboard, IApplicationService applications) : ControllerBase
{
    /// <summary>Application counts: total and per status.</summary>
    /// <remarks>
    /// No login needed. A signed-in admin also gets 200. A signed-in user without the Admin role gets 403.
    /// All counts are 0 when there are no applications.
    /// </remarks>
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Summary(CancellationToken ct) => Ok(await dashboard.GetSummaryAsync(ct));

    /// <summary>Paginated application list for the dashboard table.</summary>
    /// <remarks>Same query parameters and response as GET /api/applications, with the same access rule as the summary.</remarks>
    [HttpGet("applications")]
    [ProducesResponseType<PagedResponse<ApplicationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Applications([FromQuery] ApplicationListQuery query, CancellationToken ct)
    {
        var result = await applications.GetPagedAsync(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }
}
