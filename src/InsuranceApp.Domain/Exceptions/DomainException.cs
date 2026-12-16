namespace InsuranceApp.Domain.Exceptions;

/// <summary>Base type for business rule violations. The API maps it to HTTP 400.</summary>
public class DomainException(string message) : Exception(message);

public sealed class InvalidStatusTransitionException(Enums.ApplicationStatus from, Enums.ApplicationStatus to)
    : DomainException($"Status cannot change from '{from}' to '{to}'.")
{
    public Enums.ApplicationStatus From { get; } = from;
    public Enums.ApplicationStatus To { get; } = to;
}
