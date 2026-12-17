using InsuranceApp.Application.Abstractions;
using InsuranceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InsuranceApp.Application.Dashboard;

public sealed record DashboardSummary(int Total, int Submitted, int Underwriting, int Approved, int Rejected);

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken ct = default);
}

public sealed class DashboardService(IAppDbContext db) : IDashboardService
{
    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        // One GROUP BY query; statuses with no rows are simply missing and count as 0.
        var counts = await db.Applications.AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        int Count(ApplicationStatus s) => counts.GetValueOrDefault(s);

        return new DashboardSummary(
            Total: counts.Values.Sum(),
            Submitted: Count(ApplicationStatus.Submitted),
            Underwriting: Count(ApplicationStatus.Underwriting),
            Approved: Count(ApplicationStatus.Approved),
            Rejected: Count(ApplicationStatus.Rejected));
    }
}
