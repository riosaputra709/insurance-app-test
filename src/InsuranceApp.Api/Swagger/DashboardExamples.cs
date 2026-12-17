using InsuranceApp.Application.Dashboard;
using Swashbuckle.AspNetCore.Filters;

namespace InsuranceApp.Api.Swagger;

public sealed class DashboardSummaryExample : IExamplesProvider<DashboardSummary>
{
    public DashboardSummary GetExamples() => new(Total: 25, Submitted: 10, Underwriting: 8, Approved: 5, Rejected: 2);
}
