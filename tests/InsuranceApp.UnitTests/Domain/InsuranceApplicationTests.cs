using InsuranceApp.Domain.Entities;
using InsuranceApp.Domain.Enums;
using InsuranceApp.Domain.Exceptions;
using Shouldly;

namespace InsuranceApp.UnitTests.Domain;

public class InsuranceApplicationTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 15, 30, DateTimeKind.Utc);

    private static InsuranceApplication NewApp() => new("APP-0001", "Budi Santoso", "LIFE-01", 1200m, Now);

    [Fact]
    public void New_application_starts_as_Submitted()
    {
        var app = NewApp();

        app.Status.ShouldBe(ApplicationStatus.Submitted);
        app.CreatedAt.ShouldBe(Now);
        app.UpdatedAt.ShouldBe(Now);
        app.Id.ShouldNotBe(Guid.Empty);
    }

    [Theory]
    [InlineData(ApplicationStatus.Submitted, ApplicationStatus.Underwriting)]
    [InlineData(ApplicationStatus.Submitted, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Underwriting, ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Underwriting, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Approved, ApplicationStatus.Approved)]
    public void Allowed_transitions(ApplicationStatus from, ApplicationStatus to) =>
        InsuranceApplication.CanTransition(from, to).ShouldBeTrue();

    [Theory]
    [InlineData(ApplicationStatus.Submitted, ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Underwriting, ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.Approved, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Underwriting)]
    public void Forbidden_transitions(ApplicationStatus from, ApplicationStatus to) =>
        InsuranceApplication.CanTransition(from, to).ShouldBeFalse();

    [Fact]
    public void Update_with_invalid_transition_throws_and_keeps_data()
    {
        var app = NewApp();

        Should.Throw<InvalidStatusTransitionException>(() =>
            app.Update("APP-0002", "Other", "X", 1m, ApplicationStatus.Approved, Now.AddHours(1)));

        app.ApplicationNumber.ShouldBe("APP-0001");
        app.Status.ShouldBe(ApplicationStatus.Submitted);
        app.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Update_with_valid_transition_changes_fields_and_timestamp()
    {
        var app = NewApp();
        var later = Now.AddHours(1);

        app.Update("APP-0001", "Budi S.", "LIFE-02", 1500m, ApplicationStatus.Underwriting, later);

        app.Status.ShouldBe(ApplicationStatus.Underwriting);
        app.CustomerName.ShouldBe("Budi S.");
        app.Premium.ShouldBe(1500m);
        app.UpdatedAt.ShouldBe(later);
    }
}
