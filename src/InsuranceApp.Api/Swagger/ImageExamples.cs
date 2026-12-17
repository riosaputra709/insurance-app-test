using InsuranceApp.Application.Images;
using Swashbuckle.AspNetCore.Filters;

namespace InsuranceApp.Api.Swagger;

public sealed class ImageResponseExample : IExamplesProvider<ImageResponse>
{
    public ImageResponse GetExamples() => Sample;

    internal static readonly ImageResponse Sample = new(
        Guid.Parse("b3d5e7f9-1a2b-4c3d-8e9f-0a1b2c3d4e5f"),
        Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
        "ktp-budi.jpg", "image/jpeg", 482_311,
        new DateTime(2026, 12, 8, 10, 20, 0, DateTimeKind.Utc));
}

public sealed class ImageListExample : IExamplesProvider<ListResponse<ImageResponse>>
{
    public ListResponse<ImageResponse> GetExamples() => new([ImageResponseExample.Sample]);
}
