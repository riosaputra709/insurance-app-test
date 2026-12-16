using InsuranceApp.Domain.Enums;
using InsuranceApp.Domain.Exceptions;

namespace InsuranceApp.Domain.Entities;

public class InsuranceApplication
{
    /// <summary>
    /// Allowed status changes. Approved and Rejected are final.
    /// Submitted -> Underwriting | Rejected
    /// Underwriting -> Approved | Rejected
    /// </summary>
    private static readonly IReadOnlyDictionary<ApplicationStatus, ApplicationStatus[]> AllowedTransitions =
        new Dictionary<ApplicationStatus, ApplicationStatus[]>
        {
            [ApplicationStatus.Submitted] = [ApplicationStatus.Underwriting, ApplicationStatus.Rejected],
            [ApplicationStatus.Underwriting] = [ApplicationStatus.Approved, ApplicationStatus.Rejected],
            [ApplicationStatus.Approved] = [],
            [ApplicationStatus.Rejected] = []
        };

    private InsuranceApplication() { } // EF Core

    public InsuranceApplication(string applicationNumber, string customerName, string productCode, decimal premium, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        ApplicationNumber = applicationNumber;
        CustomerName = customerName;
        ProductCode = productCode;
        Premium = premium;
        Status = ApplicationStatus.Submitted;
        CreatedAt = nowUtc;
        UpdatedAt = nowUtc;
    }

    public Guid Id { get; private set; }
    public string ApplicationNumber { get; private set; } = null!;
    public string CustomerName { get; private set; } = null!;
    public string ProductCode { get; private set; } = null!;
    public decimal Premium { get; private set; }
    public ApplicationStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public ICollection<ApplicationImage> Images { get; private set; } = new List<ApplicationImage>();

    public static bool CanTransition(ApplicationStatus from, ApplicationStatus to) =>
        from == to || AllowedTransitions[from].Contains(to);

    public void Update(string applicationNumber, string customerName, string productCode, decimal premium,
        ApplicationStatus? newStatus, DateTime nowUtc)
    {
        if (newStatus is { } target && target != Status)
        {
            if (!CanTransition(Status, target))
                throw new InvalidStatusTransitionException(Status, target);
            Status = target;
        }

        ApplicationNumber = applicationNumber;
        CustomerName = customerName;
        ProductCode = productCode;
        Premium = premium;
        UpdatedAt = nowUtc;
    }
}
