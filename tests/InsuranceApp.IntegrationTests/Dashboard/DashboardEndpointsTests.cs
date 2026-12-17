using System.Net;
using System.Net.Http.Json;
using InsuranceApp.Application.Applications;
using InsuranceApp.Application.Auth;
using InsuranceApp.Application.Dashboard;
using Shouldly;

namespace InsuranceApp.IntegrationTests.Dashboard;

public class DashboardEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<HttpClient> AdminClientAsync()
    {
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { username = ApiFactory.AdminUsername, password = ApiFactory.AdminPassword });
        var tokens = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        return factory.CreateClient(tokens.AccessToken);
    }

    [Fact]
    public async Task Summary_without_login_returns_200()
    {
        var response = await factory.CreateClient().GetAsync("/api/dashboard/summary");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var summary = (await response.Content.ReadFromJsonAsync<DashboardSummary>())!;
        summary.Total.ShouldBe(summary.Submitted + summary.Underwriting + summary.Approved + summary.Rejected);
    }

    [Fact]
    public async Task New_registered_user_gets_403_on_summary()
    {
        var tokens = await factory.RegisterAndLoginAsync(factory.CreateClient());

        var response = await factory.CreateClient(tokens.AccessToken).GetAsync("/api/dashboard/summary");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_gets_200_on_summary()
    {
        var admin = await AdminClientAsync();

        (await admin.GetAsync("/api/dashboard/summary")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Summary_counts_new_application()
    {
        var anonymous = factory.CreateClient();
        var before = (await anonymous.GetFromJsonAsync<DashboardSummary>("/api/dashboard/summary"))!;
        var admin = await AdminClientAsync();
        await admin.PostAsJsonAsync("/api/applications", new
        {
            applicationNumber = "DASH-" + Guid.NewGuid().ToString("N")[..10], customerName = "A", productCode = "B", premium = 1
        });

        var after = (await anonymous.GetFromJsonAsync<DashboardSummary>("/api/dashboard/summary"))!;

        after.Total.ShouldBe(before.Total + 1);
        after.Submitted.ShouldBe(before.Submitted + 1);
    }

    [Fact]
    public async Task Dashboard_list_is_public_and_paginated()
    {
        var response = await factory.CreateClient().GetAsync("/api/dashboard/applications?page=1&pageSize=5&sort=createdAt%20desc");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = (await response.Content.ReadFromJsonAsync<PagedResponse<ApplicationResponse>>())!;
        page.PageSize.ShouldBe(5);
        page.Data.Count.ShouldBeLessThanOrEqualTo(5);
    }

    [Fact]
    public async Task Dashboard_list_rejects_regular_user_and_bad_query()
    {
        var tokens = await factory.RegisterAndLoginAsync(factory.CreateClient());

        (await factory.CreateClient(tokens.AccessToken).GetAsync("/api/dashboard/applications"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.CreateClient().GetAsync("/api/dashboard/applications?pageSize=0"))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Dashboard_page_is_served()
    {
        var html = await factory.CreateClient().GetStringAsync("/");

        html.ShouldContain("Insurance Application Dashboard");
    }
}
