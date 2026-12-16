using FluentValidation;
using InsuranceApp.Application.Abstractions;
using InsuranceApp.Application.Common;
using InsuranceApp.Domain.Entities;
using InsuranceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InsuranceApp.Application.Applications;

public interface IApplicationService
{
    Task<Result<ApplicationResponse>> CreateAsync(CreateApplicationRequest request, CancellationToken ct = default);
    Task<Result<PagedResponse<ApplicationResponse>>> GetPagedAsync(ApplicationListQuery query, CancellationToken ct = default);
    Task<Result<ApplicationResponse>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Result<ApplicationResponse>> UpdateAsync(Guid id, UpdateApplicationRequest request, CancellationToken ct = default);
    Task<Result> DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class ApplicationService(
    IAppDbContext db,
    IValidator<CreateApplicationRequest> createValidator,
    IValidator<UpdateApplicationRequest> updateValidator,
    IValidator<ApplicationListQuery> queryValidator,
    TimeProvider clock,
    ILogger<ApplicationService> logger) : IApplicationService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static Error NotFound(Guid id) => Error.NotFound($"Application '{id}' was not found.");

    private static Error DuplicateNumber(string number) =>
        Error.Conflict($"Application number '{number}' already exists.");

    public async Task<Result<ApplicationResponse>> CreateAsync(CreateApplicationRequest request, CancellationToken ct = default)
    {
        var validation = await createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        var number = request.ApplicationNumber!.Trim();
        if (await db.Applications.AnyAsync(a => a.ApplicationNumber == number, ct))
            return DuplicateNumber(number);

        var application = new InsuranceApplication(
            number, request.CustomerName!.Trim(), request.ProductCode!.Trim(), request.Premium!.Value, Now);

        db.Applications.Add(application);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Application {ApplicationId} ({ApplicationNumber}) created", application.Id, number);
        return ApplicationResponse.From(application);
    }

    public async Task<Result<PagedResponse<ApplicationResponse>>> GetPagedAsync(ApplicationListQuery query, CancellationToken ct = default)
    {
        var validation = await queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        var page = query.Page ?? ApplicationListQuery.DefaultPage;
        var pageSize = query.PageSize ?? ApplicationListQuery.DefaultPageSize;
        ApplicationListQueryExtensions.TryParseSort(query.Sort, out var descending);

        var source = db.Applications.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = Enum.Parse<ApplicationStatus>(query.Status, ignoreCase: true);
            source = source.Where(a => a.Status == status);
        }

        var totalCount = await source.CountAsync(ct);

        // Id as tie-breaker keeps page boundaries stable when rows share a timestamp.
        var ordered = descending
            ? source.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            : source.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new ApplicationResponse(
                a.Id, a.ApplicationNumber, a.CustomerName, a.ProductCode, a.Premium, a.Status, a.CreatedAt, a.UpdatedAt))
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResponse<ApplicationResponse>(items, page, pageSize, totalCount, totalPages);
    }

    public async Task<Result<ApplicationResponse>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var application = await db.Applications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
        return application is null ? NotFound(id) : ApplicationResponse.From(application);
    }

    public async Task<Result<ApplicationResponse>> UpdateAsync(Guid id, UpdateApplicationRequest request, CancellationToken ct = default)
    {
        var application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (application is null) return NotFound(id);

        var validation = await updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return Error.Validation(validation);

        if (request.Status is { } target && !InsuranceApplication.CanTransition(application.Status, target))
            return Error.Validation("status", $"Status cannot change from '{application.Status}' to '{target}'.");

        var number = request.ApplicationNumber!.Trim();
        if (number != application.ApplicationNumber &&
            await db.Applications.AnyAsync(a => a.ApplicationNumber == number && a.Id != id, ct))
            return DuplicateNumber(number);

        var previousStatus = application.Status;
        application.Update(number, request.CustomerName!.Trim(), request.ProductCode!.Trim(),
            request.Premium!.Value, request.Status, Now);
        await db.SaveChangesAsync(ct);

        if (previousStatus != application.Status)
            logger.LogInformation("Application {ApplicationId} status {From} -> {To}", id, previousStatus, application.Status);

        return ApplicationResponse.From(application);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var application = await db.Applications.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (application is null) return NotFound(id);

        // Images go with it (ON DELETE CASCADE in the database).
        db.Applications.Remove(application);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Application {ApplicationId} deleted", id);
        return Result.Success();
    }
}
