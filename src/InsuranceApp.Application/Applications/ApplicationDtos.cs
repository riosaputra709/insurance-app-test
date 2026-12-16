using InsuranceApp.Domain.Entities;
using InsuranceApp.Domain.Enums;

namespace InsuranceApp.Application.Applications;

public sealed record CreateApplicationRequest(
    string? ApplicationNumber,
    string? CustomerName,
    string? ProductCode,
    decimal? Premium);

/// <summary>Same fields as create, plus an optional status. Status changes follow the transition rules.</summary>
public sealed record UpdateApplicationRequest(
    string? ApplicationNumber,
    string? CustomerName,
    string? ProductCode,
    decimal? Premium,
    ApplicationStatus? Status);

public sealed record ApplicationResponse(
    Guid Id,
    string ApplicationNumber,
    string CustomerName,
    string ProductCode,
    decimal Premium,
    ApplicationStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static ApplicationResponse From(InsuranceApplication a) =>
        new(a.Id, a.ApplicationNumber, a.CustomerName, a.ProductCode, a.Premium, a.Status, a.CreatedAt, a.UpdatedAt);
}

/// <summary>Query string of GET /api/applications.</summary>
public sealed class ApplicationListQuery
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;
    public const string SortCreatedAtDesc = "createdAt desc";
    public const string SortCreatedAtAsc = "createdAt asc";

    /// <summary>Page number, 1 or greater. Default 1.</summary>
    public int? Page { get; init; }

    /// <summary>Items per page, 1 to 100. Default 10.</summary>
    public int? PageSize { get; init; }

    /// <summary>Optional filter: Submitted, Underwriting, Approved or Rejected.</summary>
    public string? Status { get; init; }

    /// <summary>"createdAt desc" (default) or "createdAt asc".</summary>
    public string? Sort { get; init; }
}

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Data,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
