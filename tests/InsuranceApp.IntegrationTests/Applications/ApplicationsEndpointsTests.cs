using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InsuranceApp.Application.Applications;
using Shouldly;

namespace InsuranceApp.IntegrationTests.Applications;

public class ApplicationsEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var tokens = await factory.RegisterAndLoginAsync(factory.CreateClient());
        _client = factory.CreateClient(tokens.AccessToken);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string NewNumber() => "APP-" + Guid.NewGuid().ToString("N")[..10];

    private async Task<ApplicationResponse> CreateAsync(string? number = null)
    {
        var response = await _client.PostAsJsonAsync("/api/applications",
            new { applicationNumber = number ?? NewNumber(), customerName = "Budi Santoso", productCode = "LIFE-01", premium = 1200.00m });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ApplicationResponse>(Json))!;
    }

    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "POST", "/api/applications" },
        { "GET", "/api/applications" },
        { "GET", $"/api/applications/{Guid.NewGuid()}" },
        { "PUT", $"/api/applications/{Guid.NewGuid()}" },
        { "DELETE", $"/api/applications/{Guid.NewGuid()}" }
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task Endpoints_without_token_return_401(string method, string url)
    {
        var anonymous = factory.CreateClient();

        var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new { })
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_returns_201_with_location_and_Submitted_status()
    {
        var number = NewNumber();

        var response = await _client.PostAsJsonAsync("/api/applications",
            new { applicationNumber = number, customerName = "Budi", productCode = "LIFE-01", premium = 1200.50m, status = "Approved" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();
        var body = (await response.Content.ReadFromJsonAsync<ApplicationResponse>(Json))!;
        body.Status.ShouldBe(Domain.Enums.ApplicationStatus.Submitted); // client status is ignored
        body.ApplicationNumber.ShouldBe(number);
        body.Premium.ShouldBe(1200.50m);
    }

    [Fact]
    public async Task Create_missing_fields_returns_400_with_errors()
    {
        var response = await _client.PostAsJsonAsync("/api/applications", new { customerName = "Budi" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors");
        errors.TryGetProperty("applicationNumber", out _).ShouldBeTrue();
        errors.TryGetProperty("premium", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Create_zero_premium_returns_400_and_is_not_saved()
    {
        var number = NewNumber();

        var response = await _client.PostAsJsonAsync("/api/applications",
            new { applicationNumber = number, customerName = "Budi", productCode = "LIFE-01", premium = 0 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var retry = await _client.PostAsJsonAsync("/api/applications",
            new { applicationNumber = number, customerName = "Budi", productCode = "LIFE-01", premium = 1 });
        retry.StatusCode.ShouldBe(HttpStatusCode.Created); // number was free, so nothing was saved before
    }

    [Fact]
    public async Task Create_duplicate_number_returns_409()
    {
        var existing = await CreateAsync();

        var response = await _client.PostAsJsonAsync("/api/applications",
            new { applicationNumber = existing.ApplicationNumber, customerName = "X", productCode = "Y", premium = 5 });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Get_by_id_returns_200_or_404()
    {
        var created = await CreateAsync();

        var found = await _client.GetAsync($"/api/applications/{created.Id}");
        var missing = await _client.GetAsync($"/api/applications/{Guid.NewGuid()}");
        var notAGuid = await _client.GetAsync("/api/applications/999");

        found.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await found.Content.ReadFromJsonAsync<ApplicationResponse>(Json))!.Id.ShouldBe(created.Id);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        notAGuid.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_returns_data_wrapper_with_paging_info()
    {
        for (var i = 0; i < 3; i++) await CreateAsync();

        var response = await _client.GetAsync("/api/applications?page=1&pageSize=2&sort=createdAt%20desc");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = (await response.Content.ReadFromJsonAsync<PagedResponse<ApplicationResponse>>(Json))!;
        page.Data.Count.ShouldBe(2);
        page.PageSize.ShouldBe(2);
        page.TotalCount.ShouldBeGreaterThanOrEqualTo(3);
        page.Data[0].CreatedAt.ShouldBeGreaterThanOrEqualTo(page.Data[1].CreatedAt);
    }

    [Fact]
    public async Task List_filters_by_status()
    {
        var created = await CreateAsync();
        await _client.PutAsJsonAsync($"/api/applications/{created.Id}", new
        {
            created.ApplicationNumber, created.CustomerName, created.ProductCode, created.Premium, status = "Underwriting"
        });

        var page = (await _client.GetFromJsonAsync<PagedResponse<ApplicationResponse>>(
            "/api/applications?status=Underwriting&pageSize=100", Json))!;

        page.Data.ShouldNotBeEmpty();
        page.Data.ShouldAllBe(a => a.Status == Domain.Enums.ApplicationStatus.Underwriting);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=Pending")]
    [InlineData("sort=premium%20asc")]
    public async Task List_invalid_query_returns_400(string query)
    {
        var response = await _client.GetAsync($"/api/applications?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_returns_200_and_persists_changes()
    {
        var created = await CreateAsync();

        var response = await _client.PutAsJsonAsync($"/api/applications/{created.Id}", new
        {
            created.ApplicationNumber, customerName = "Budi S.", created.ProductCode, premium = 1500m, status = "Underwriting"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = (await _client.GetFromJsonAsync<ApplicationResponse>($"/api/applications/{created.Id}", Json))!;
        stored.CustomerName.ShouldBe("Budi S.");
        stored.Premium.ShouldBe(1500m);
        stored.Status.ShouldBe(Domain.Enums.ApplicationStatus.Underwriting);
    }

    [Fact]
    public async Task Update_nonexistent_returns_404()
    {
        var response = await _client.PutAsJsonAsync($"/api/applications/{Guid.NewGuid()}",
            new { applicationNumber = "A", customerName = "B", productCode = "C", premium = 1 });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_invalid_data_or_transition_returns_400_and_keeps_data()
    {
        var created = await CreateAsync();

        var invalid = await _client.PutAsJsonAsync($"/api/applications/{created.Id}",
            new { created.ApplicationNumber, customerName = "", created.ProductCode, created.Premium });
        var badTransition = await _client.PutAsJsonAsync($"/api/applications/{created.Id}",
            new { created.ApplicationNumber, created.CustomerName, created.ProductCode, created.Premium, status = "Approved" });

        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        badTransition.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var stored = (await _client.GetFromJsonAsync<ApplicationResponse>($"/api/applications/{created.Id}", Json))!;
        stored.ShouldBe(created);
    }

    [Fact]
    public async Task Update_to_existing_number_returns_409()
    {
        var first = await CreateAsync();
        var second = await CreateAsync();

        var response = await _client.PutAsJsonAsync($"/api/applications/{second.Id}",
            new { applicationNumber = first.ApplicationNumber, second.CustomerName, second.ProductCode, second.Premium });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Delete_returns_204_then_404()
    {
        var created = await CreateAsync();

        (await _client.DeleteAsync($"/api/applications/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/api/applications/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"/api/applications/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
