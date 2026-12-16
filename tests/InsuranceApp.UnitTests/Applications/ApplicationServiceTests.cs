using InsuranceApp.Application.Applications;
using InsuranceApp.Application.Common;
using InsuranceApp.Domain.Enums;
using InsuranceApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace InsuranceApp.UnitTests.Applications;

public class ApplicationServiceTests : IDisposable
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly ApplicationService _sut;

    public ApplicationServiceTests()
    {
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        _sut = new ApplicationService(_db,
            new CreateApplicationRequestValidator(), new UpdateApplicationRequestValidator(),
            new ApplicationListQueryValidator(), _clock, NullLogger<ApplicationService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private static CreateApplicationRequest NewRequest(string number = "APP-0001", decimal premium = 1200m) =>
        new(number, "Budi Santoso", "LIFE-01", premium);

    private async Task<ApplicationResponse> CreateAsync(string number = "APP-0001")
    {
        var created = await _sut.CreateAsync(NewRequest(number));
        _clock.Advance(TimeSpan.FromMinutes(1)); // distinct created_at for sort tests
        return created.Value;
    }

    private static UpdateApplicationRequest UpdateFrom(ApplicationResponse a, ApplicationStatus? status = null,
        string? number = null, decimal? premium = null) =>
        new(number ?? a.ApplicationNumber, a.CustomerName, a.ProductCode, premium ?? a.Premium, status);

    // ---------- create ----------

    [Fact]
    public async Task Create_saves_with_Submitted_status_and_new_id()
    {
        var result = await _sut.CreateAsync(NewRequest());

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(ApplicationStatus.Submitted);
        result.Value.Id.ShouldNotBe(Guid.Empty);
        result.Value.CreatedAt.ShouldBe(_clock.GetUtcNow().UtcDateTime);
        (await _db.Applications.SingleAsync()).Id.ShouldBe(result.Value.Id);
    }

    [Fact]
    public async Task Create_trims_text_fields()
    {
        var result = await _sut.CreateAsync(new CreateApplicationRequest("  APP-9 ", " Siti ", " HEALTH-02 ", 10m));

        result.Value.ApplicationNumber.ShouldBe("APP-9");
        result.Value.CustomerName.ShouldBe("Siti");
        result.Value.ProductCode.ShouldBe("HEALTH-02");
    }

    [Fact]
    public async Task Create_missing_fields_returns_validation_errors_and_saves_nothing()
    {
        var result = await _sut.CreateAsync(new CreateApplicationRequest(null, "", null, null));

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.Keys.ShouldBe(
            ["applicationNumber", "customerName", "productCode", "premium"], ignoreOrder: true);
        (await _db.Applications.AnyAsync()).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.123)]
    public async Task Create_invalid_premium_returns_validation_error(decimal premium)
    {
        var result = await _sut.CreateAsync(NewRequest(premium: premium));

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey("premium");
        (await _db.Applications.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Create_duplicate_number_returns_conflict_and_keeps_original()
    {
        var original = await CreateAsync("APP-0001");

        var result = await _sut.CreateAsync(new CreateApplicationRequest("APP-0001", "Other", "X", 1m));

        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        var stored = await _db.Applications.SingleAsync();
        stored.CustomerName.ShouldBe(original.CustomerName);
    }

    // ---------- list ----------

    [Fact]
    public async Task List_empty_database_returns_empty_data()
    {
        var result = await _sut.GetPagedAsync(new ApplicationListQuery());

        result.Value.Data.ShouldBeEmpty();
        result.Value.TotalCount.ShouldBe(0);
        result.Value.TotalPages.ShouldBe(0);
    }

    [Fact]
    public async Task List_paginates_25_items_into_3_pages_without_duplicates()
    {
        for (var i = 1; i <= 25; i++) await CreateAsync($"APP-{i:0000}");

        var p1 = (await _sut.GetPagedAsync(new ApplicationListQuery { Page = 1, PageSize = 10 })).Value;
        var p2 = (await _sut.GetPagedAsync(new ApplicationListQuery { Page = 2, PageSize = 10 })).Value;
        var p3 = (await _sut.GetPagedAsync(new ApplicationListQuery { Page = 3, PageSize = 10 })).Value;

        p1.Data.Count.ShouldBe(10);
        p1.TotalCount.ShouldBe(25);
        p1.TotalPages.ShouldBe(3);
        p3.Data.Count.ShouldBe(5);
        p1.Data.Select(a => a.Id).Intersect(p2.Data.Select(a => a.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task List_defaults_to_newest_first_and_supports_ascending()
    {
        await CreateAsync("APP-OLD");
        await CreateAsync("APP-NEW");

        var desc = (await _sut.GetPagedAsync(new ApplicationListQuery())).Value;
        var asc = (await _sut.GetPagedAsync(new ApplicationListQuery { Sort = "createdAt asc" })).Value;

        desc.Data[0].ApplicationNumber.ShouldBe("APP-NEW");
        asc.Data[0].ApplicationNumber.ShouldBe("APP-OLD");
    }

    [Fact]
    public async Task List_filters_by_status()
    {
        var a = await CreateAsync("APP-1");
        await CreateAsync("APP-2");
        await _sut.UpdateAsync(a.Id, UpdateFrom(a, ApplicationStatus.Rejected));

        var result = (await _sut.GetPagedAsync(new ApplicationListQuery { Status = "rejected" })).Value;

        result.Data.ShouldHaveSingleItem().ApplicationNumber.ShouldBe("APP-1");
        result.TotalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(0, null, null, null)]
    [InlineData(null, 0, null, null)]
    [InlineData(null, 101, null, null)]
    [InlineData(null, null, "Pending", null)]
    [InlineData(null, null, null, "premium desc")]
    public async Task List_invalid_query_returns_validation_error(int? page, int? pageSize, string? status, string? sort)
    {
        var result = await _sut.GetPagedAsync(new ApplicationListQuery
            { Page = page, PageSize = pageSize, Status = status, Sort = sort });

        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    // ---------- get by id ----------

    [Fact]
    public async Task GetById_returns_application_or_not_found()
    {
        var created = await CreateAsync();

        (await _sut.GetByIdAsync(created.Id)).Value.ShouldBe(created);
        (await _sut.GetByIdAsync(Guid.NewGuid())).Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    // ---------- update ----------

    [Fact]
    public async Task Update_changes_fields_status_and_updated_at()
    {
        var created = await CreateAsync();

        var result = await _sut.UpdateAsync(created.Id, UpdateFrom(created, ApplicationStatus.Underwriting, premium: 1500m));

        result.Value.Status.ShouldBe(ApplicationStatus.Underwriting);
        result.Value.Premium.ShouldBe(1500m);
        result.Value.UpdatedAt.ShouldBeGreaterThan(created.UpdatedAt);
        result.Value.CreatedAt.ShouldBe(created.CreatedAt);
    }

    [Fact]
    public async Task Update_without_status_keeps_status()
    {
        var created = await CreateAsync();

        var result = await _sut.UpdateAsync(created.Id, UpdateFrom(created, status: null, premium: 99m));

        result.Value.Status.ShouldBe(ApplicationStatus.Submitted);
    }

    [Fact]
    public async Task Update_nonexistent_returns_not_found()
    {
        var result = await _sut.UpdateAsync(Guid.NewGuid(),
            new UpdateApplicationRequest("APP-1", "A", "B", 1m, null));

        result.Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Update_invalid_data_returns_validation_error_and_keeps_data()
    {
        var created = await CreateAsync();

        var result = await _sut.UpdateAsync(created.Id, UpdateFrom(created, premium: 0m));

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        (await _db.Applications.AsNoTracking().SingleAsync()).Premium.ShouldBe(created.Premium);
    }

    [Fact]
    public async Task Update_invalid_status_transition_returns_validation_error_on_status()
    {
        var created = await CreateAsync();

        var result = await _sut.UpdateAsync(created.Id, UpdateFrom(created, ApplicationStatus.Approved));

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey("status");
        (await _db.Applications.AsNoTracking().SingleAsync()).Status.ShouldBe(ApplicationStatus.Submitted);
    }

    [Fact]
    public async Task Update_to_number_used_by_another_returns_conflict()
    {
        await CreateAsync("APP-1");
        var second = await CreateAsync("APP-2");

        var result = await _sut.UpdateAsync(second.Id, UpdateFrom(second, number: "APP-1"));

        result.Error!.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public async Task Update_to_new_unique_number_succeeds()
    {
        var created = await CreateAsync("APP-1");

        var result = await _sut.UpdateAsync(created.Id, UpdateFrom(created, number: "APP-1-REV"));

        result.Value.ApplicationNumber.ShouldBe("APP-1-REV");
    }

    // ---------- delete ----------

    [Fact]
    public async Task Delete_removes_application_and_second_delete_is_not_found()
    {
        var created = await CreateAsync();

        (await _sut.DeleteAsync(created.Id)).IsSuccess.ShouldBeTrue();

        (await _sut.GetByIdAsync(created.Id)).Error!.Type.ShouldBe(ErrorType.NotFound);
        (await _sut.DeleteAsync(created.Id)).Error!.Type.ShouldBe(ErrorType.NotFound);
    }
}
