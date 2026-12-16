using FluentValidation;
using InsuranceApp.Domain.Enums;

namespace InsuranceApp.Application.Applications;

public static class ApplicationRules
{
    public const int ApplicationNumberMaxLength = 50;
    public const int CustomerNameMaxLength = 200;
    public const int ProductCodeMaxLength = 50;
    public const decimal PremiumMax = 9_999_999_999_999_999.99m; // fits numeric(18,2)

    public static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;
}

/// <summary>Rules shared by create and update.</summary>
internal static class ApplicationFieldRules
{
    public static void AddFieldRules<T>(
        AbstractValidator<T> v,
        System.Linq.Expressions.Expression<Func<T, string?>> applicationNumber,
        System.Linq.Expressions.Expression<Func<T, string?>> customerName,
        System.Linq.Expressions.Expression<Func<T, string?>> productCode,
        System.Linq.Expressions.Expression<Func<T, decimal?>> premium)
    {
        v.RuleFor(applicationNumber)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Application number is required.")
            .MaximumLength(ApplicationRules.ApplicationNumberMaxLength)
                .WithMessage($"Application number must be at most {ApplicationRules.ApplicationNumberMaxLength} characters.");

        v.RuleFor(customerName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Customer name is required.")
            .MaximumLength(ApplicationRules.CustomerNameMaxLength)
                .WithMessage($"Customer name must be at most {ApplicationRules.CustomerNameMaxLength} characters.");

        v.RuleFor(productCode)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Product code is required.")
            .MaximumLength(ApplicationRules.ProductCodeMaxLength)
                .WithMessage($"Product code must be at most {ApplicationRules.ProductCodeMaxLength} characters.");

        v.RuleFor(premium)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Premium is required.")
            .GreaterThan(0).WithMessage("Premium must be greater than 0.")
            .LessThanOrEqualTo(ApplicationRules.PremiumMax).WithMessage("Premium is too large.")
            .Must(p => ApplicationRules.HasAtMostTwoDecimals(p!.Value))
                .WithMessage("Premium must have at most 2 decimal places.");
    }
}

public sealed class CreateApplicationRequestValidator : AbstractValidator<CreateApplicationRequest>
{
    public CreateApplicationRequestValidator() =>
        ApplicationFieldRules.AddFieldRules(this, x => x.ApplicationNumber, x => x.CustomerName, x => x.ProductCode, x => x.Premium);
}

public sealed class UpdateApplicationRequestValidator : AbstractValidator<UpdateApplicationRequest>
{
    public UpdateApplicationRequestValidator()
    {
        ApplicationFieldRules.AddFieldRules(this, x => x.ApplicationNumber, x => x.CustomerName, x => x.ProductCode, x => x.Premium);
        RuleFor(x => x.Status).IsInEnum().WithMessage("Status must be Submitted, Underwriting, Approved or Rejected.");
    }
}

public sealed class ApplicationListQueryValidator : AbstractValidator<ApplicationListQuery>
{
    public ApplicationListQueryValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).When(x => x.Page.HasValue)
            .WithMessage("Page must be 1 or greater.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, ApplicationListQuery.MaxPageSize).When(x => x.PageSize.HasValue)
            .WithMessage($"Page size must be between 1 and {ApplicationListQuery.MaxPageSize}.");

        RuleFor(x => x.Status)
            .Must(s => Enum.TryParse<ApplicationStatus>(s, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            .When(x => !string.IsNullOrWhiteSpace(x.Status))
            .WithMessage("Status must be Submitted, Underwriting, Approved or Rejected.");

        RuleFor(x => x.Sort)
            .Must(s => ApplicationListQueryExtensions.TryParseSort(s, out _))
            .WithMessage($"Sort must be '{ApplicationListQuery.SortCreatedAtDesc}' or '{ApplicationListQuery.SortCreatedAtAsc}'.");
    }
}

public static class ApplicationListQueryExtensions
{
    /// <summary>Parses the sort value. Empty means the default, newest first.</summary>
    public static bool TryParseSort(string? sort, out bool descending)
    {
        descending = true;
        if (string.IsNullOrWhiteSpace(sort)) return true;

        var parts = sort.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !parts[0].Equals("createdAt", StringComparison.OrdinalIgnoreCase))
            return false;

        if (parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase)) return true;
        if (parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase)) { descending = false; return true; }
        return false;
    }
}
