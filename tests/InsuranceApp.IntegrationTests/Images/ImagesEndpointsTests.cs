using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using InsuranceApp.Application.Applications;
using InsuranceApp.Application.Images;
using Shouldly;

namespace InsuranceApp.IntegrationTests.Images;

public class ImagesEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const int FiveMb = 5 * 1024 * 1024;

    private HttpClient _client = null!;
    private Guid _applicationId;

    public async Task InitializeAsync()
    {
        var tokens = await factory.RegisterAndLoginAsync(factory.CreateClient());
        _client = factory.CreateClient(tokens.AccessToken);

        var created = await _client.PostAsJsonAsync("/api/applications", new
        {
            applicationNumber = "APP-" + Guid.NewGuid().ToString("N")[..10],
            customerName = "Budi", productCode = "LIFE-01", premium = 100
        });
        _applicationId = (await created.Content.ReadFromJsonAsync<ApplicationResponse>())!.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static byte[] Image(byte[] header, int size)
    {
        var data = new byte[size];
        header.CopyTo(data, 0);
        return data;
    }

    private static byte[] Jpeg(int size = 1000) => Image([0xFF, 0xD8, 0xFF, 0xE0], size);
    private static byte[] Png(int size = 1000) => Image([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], size);

    private Task<HttpResponseMessage> UploadAsync(byte[] data, string fileName, string contentType = "image/jpeg",
        Guid? applicationId = null, HttpClient? client = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return (client ?? _client).PostAsync($"/api/applications/{applicationId ?? _applicationId}/images", form);
    }

    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "POST", $"/api/applications/{Guid.NewGuid()}/images" },
        { "GET", $"/api/applications/{Guid.NewGuid()}/images" },
        { "GET", $"/api/images/{Guid.NewGuid()}" },
        { "DELETE", $"/api/images/{Guid.NewGuid()}" }
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task Endpoints_without_token_return_401(string method, string url)
    {
        var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Upload_jpg_returns_201_and_content_round_trips()
    {
        var data = Jpeg(2048);

        var response = await UploadAsync(data, "ktp.jpg");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var image = (await response.Content.ReadFromJsonAsync<ImageResponse>())!;
        image.ContentType.ShouldBe("image/jpeg");
        image.FileSize.ShouldBe(2048);
        image.FileName.ShouldBe("ktp.jpg");

        var content = await _client.GetAsync($"/api/images/{image.Id}");
        content.StatusCode.ShouldBe(HttpStatusCode.OK);
        content.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        (await content.Content.ReadAsByteArrayAsync()).ShouldBe(data);
    }

    [Fact]
    public async Task Upload_png_returns_201()
    {
        var response = await UploadAsync(Png(), "scan.png", "image/png");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Upload_pdf_returns_400_and_nothing_is_stored()
    {
        var response = await UploadAsync("%PDF-1.7 fake"u8.ToArray(), "doc.pdf", "application/pdf");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var list = await _client.GetFromJsonAsync<ListResponse<ImageResponse>>($"/api/applications/{_applicationId}/images");
        list!.Data.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upload_pdf_disguised_as_jpg_returns_400()
    {
        var response = await UploadAsync("%PDF-1.7 fake"u8.ToArray(), "fake.jpg", "image/jpeg");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_just_over_5_MB_returns_413()
    {
        var response = await UploadAsync(Jpeg(FiveMb + 1), "big.jpg");

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Upload_far_over_5_MB_returns_413_before_reading_the_body()
    {
        var response = await UploadAsync(Jpeg(FiveMb * 2), "huge.jpg");

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Upload_without_file_returns_400()
    {
        var response = await _client.PostAsync($"/api/applications/{_applicationId}/images",
            new MultipartFormDataContent { { new StringContent("x"), "other" } });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Upload_to_unknown_application_returns_404()
    {
        var response = await UploadAsync(Jpeg(), "a.jpg", applicationId: Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_returns_metadata_without_image_bytes()
    {
        await UploadAsync(Jpeg(), "a.jpg");
        await UploadAsync(Png(), "b.png", "image/png");

        var response = await _client.GetAsync($"/api/applications/{_applicationId}/images");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain("imageData");
        var list = (await response.Content.ReadFromJsonAsync<ListResponse<ImageResponse>>())!;
        list.Data.Select(i => i.FileName).ShouldBe(["a.jpg", "b.png"]);
    }

    [Fact]
    public async Task Get_unknown_image_returns_404()
    {
        (await _client.GetAsync($"/api/images/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_returns_204_then_404()
    {
        var image = (await (await UploadAsync(Jpeg(), "a.jpg")).Content.ReadFromJsonAsync<ImageResponse>())!;

        (await _client.DeleteAsync($"/api/images/{image.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/api/images/{image.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"/api/images/{image.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_application_removes_its_images()
    {
        var image = (await (await UploadAsync(Jpeg(), "a.jpg")).Content.ReadFromJsonAsync<ImageResponse>())!;

        await _client.DeleteAsync($"/api/applications/{_applicationId}");

        (await _client.GetAsync($"/api/images/{image.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
