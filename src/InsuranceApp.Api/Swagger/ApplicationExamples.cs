using InsuranceApp.Application.Applications;
using InsuranceApp.Domain.Enums;
using Swashbuckle.AspNetCore.Filters;

namespace InsuranceApp.Api.Swagger;

public sealed class CreateApplicationRequestExample : IExamplesProvider<CreateApplicationRequest>
{
    public CreateApplicationRequest GetExamples() => new("APP-0001", "Budi Santoso", "LIFE-01", 1200.00m);
}

public sealed class UpdateApplicationRequestExample : IExamplesProvider<UpdateApplicationRequest>
{
    public UpdateApplicationRequest GetExamples() =>
        new("APP-0001", "Budi Santoso", "LIFE-01", 1350.50m, ApplicationStatus.Underwriting);
}

public sealed class ApplicationResponseExample : IExamplesProvider<ApplicationResponse>
{
    public ApplicationResponse GetExamples() => Sample;

    internal static readonly ApplicationResponse Sample = new(
        Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
        "APP-0001", "Budi Santoso", "LIFE-01", 1200.00m, ApplicationStatus.Submitted,
        new DateTime(2026, 12, 8, 10, 15, 30, DateTimeKind.Utc),
        new DateTime(2026, 12, 8, 10, 15, 30, DateTimeKind.Utc));
}

public sealed class ApplicationPageExample : IExamplesProvider<PagedResponse<ApplicationResponse>>
{
    public PagedResponse<ApplicationResponse> GetExamples() =>
        new([ApplicationResponseExample.Sample], Page: 1, PageSize: 10, TotalCount: 25, TotalPages: 3);
}
