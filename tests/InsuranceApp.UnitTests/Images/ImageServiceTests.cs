using InsuranceApp.Application.Common;
using InsuranceApp.Application.Images;
using InsuranceApp.Domain.Entities;
using InsuranceApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace InsuranceApp.UnitTests.Images;

internal static class TestImages
{
    public static byte[] Png(int size = 100) => Fill([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], size);
    public static byte[] Jpeg(int size = 100) => Fill([0xFF, 0xD8, 0xFF, 0xE0], size);
    public static byte[] Pdf(int size = 100) => Fill("%PDF-1.7"u8.ToArray(), size);

    private static byte[] Fill(byte[] header, int size)
    {
        var data = new byte[size];
        header.CopyTo(data, 0);
        return data;
    }
}

public class ImageFormatDetectorTests
{
    [Fact]
    public void Detects_png_and_jpeg_from_content()
    {
        ImageFormatDetector.Detect(TestImages.Png()).ShouldBe(ImageFormatDetector.Png);
        ImageFormatDetector.Detect(TestImages.Jpeg()).ShouldBe(ImageFormatDetector.Jpeg);
    }

    [Fact]
    public void Rejects_other_content() => ImageFormatDetector.Detect(TestImages.Pdf()).ShouldBeNull();

    [Fact]
    public void Rejects_too_short_content() => ImageFormatDetector.Detect(new byte[] { 0xFF, 0xD8 }).ShouldBeNull();
}

public class FileNameSanitizerTests
{
    [Theory]
    [InlineData("photo.jpg", "photo.jpg")]
    [InlineData("../../etc/passwd.png", "passwd.png")]
    [InlineData(@"C:\Users\x\ktp.jpeg", "ktp.jpeg")]
    [InlineData("bad\u0000name.png", "badname.png")]
    [InlineData("", "image")]
    [InlineData(null, "image")]
    public void Sanitizes(string? input, string expected) => ImageService.SanitizeFileName(input).ShouldBe(expected);

    [Fact]
    public void Long_name_is_cut_and_keeps_extension()
    {
        var name = ImageService.SanitizeFileName(new string('a', 300) + ".png");

        name.Length.ShouldBe(ImageRules.FileNameMaxLength);
        name.ShouldEndWith(".png");
    }
}

public class ImageServiceTests : IDisposable
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly ImageService _sut;
    private readonly Guid _applicationId;

    public ImageServiceTests()
    {
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        _sut = new ImageService(_db, _clock, NullLogger<ImageService>.Instance);

        var application = new InsuranceApplication("APP-1", "Budi", "LIFE-01", 100m, _clock.GetUtcNow().UtcDateTime);
        _db.Applications.Add(application);
        _db.SaveChanges();
        _applicationId = application.Id;
    }

    public void Dispose() => _db.Dispose();

    private Task<Result<ImageResponse>> UploadAsync(byte[] data, string fileName, Guid? applicationId = null, long? length = null) =>
        _sut.UploadAsync(applicationId ?? _applicationId, fileName, length ?? data.LongLength, new MemoryStream(data));

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("photo.JPEG")]
    public async Task Upload_valid_jpeg_stores_bytes_and_metadata(string fileName)
    {
        var data = TestImages.Jpeg(1234);

        var result = await UploadAsync(data, fileName);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContentType.ShouldBe("image/jpeg");
        result.Value.FileSize.ShouldBe(1234);
        result.Value.FileName.ShouldBe(fileName);
        var stored = await _db.ApplicationImages.SingleAsync();
        stored.ImageData.ShouldBe(data);
        stored.ApplicationId.ShouldBe(_applicationId);
    }

    [Fact]
    public async Task Upload_valid_png_stores_png_content_type()
    {
        var result = await UploadAsync(TestImages.Png(), "scan.png");

        result.Value.ContentType.ShouldBe("image/png");
    }

    [Fact]
    public async Task Upload_pdf_returns_validation_error_and_stores_nothing()
    {
        var result = await UploadAsync(TestImages.Pdf(), "doc.pdf");

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        (await _db.ApplicationImages.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Upload_pdf_renamed_to_jpg_is_rejected_by_content_check()
    {
        var result = await UploadAsync(TestImages.Pdf(), "fake.jpg");

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!["file"][0].ShouldContain("not a valid JPG or PNG");
    }

    [Fact]
    public async Task Upload_png_content_with_jpg_extension_is_rejected()
    {
        var result = await UploadAsync(TestImages.Png(), "mismatch.jpg");

        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task Upload_over_5_MB_returns_payload_too_large()
    {
        var result = await UploadAsync(TestImages.Jpeg((int)ImageRules.MaxFileBytes + 1), "big.jpg");

        result.Error!.Type.ShouldBe(ErrorType.PayloadTooLarge);
        (await _db.ApplicationImages.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Upload_exactly_5_MB_is_accepted()
    {
        var result = await UploadAsync(TestImages.Jpeg((int)ImageRules.MaxFileBytes), "max.jpg");

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Upload_with_understated_length_is_still_size_checked()
    {
        var result = await UploadAsync(TestImages.Jpeg((int)ImageRules.MaxFileBytes + 10), "liar.jpg", length: 10);

        result.Error!.Type.ShouldBe(ErrorType.PayloadTooLarge);
    }

    [Fact]
    public async Task Upload_empty_or_missing_file_returns_validation_error()
    {
        (await _sut.UploadAsync(_applicationId, "x.jpg", 0, null)).Error!.Type.ShouldBe(ErrorType.Validation);
        (await UploadAsync([], "x.jpg")).Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task Upload_to_unknown_application_returns_not_found()
    {
        var result = await UploadAsync(TestImages.Jpeg(), "a.jpg", applicationId: Guid.NewGuid());

        result.Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task List_returns_metadata_in_upload_order()
    {
        await UploadAsync(TestImages.Jpeg(), "first.jpg");
        _clock.Advance(TimeSpan.FromSeconds(1));
        await UploadAsync(TestImages.Png(), "second.png");

        var result = await _sut.ListAsync(_applicationId);

        result.Value.Data.Select(i => i.FileName).ShouldBe(["first.jpg", "second.png"]);
    }

    [Fact]
    public async Task List_for_application_without_images_is_empty_and_unknown_is_not_found()
    {
        (await _sut.ListAsync(_applicationId)).Value.Data.ShouldBeEmpty();
        (await _sut.ListAsync(Guid.NewGuid())).Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetContent_returns_original_bytes_or_not_found()
    {
        var data = TestImages.Png(500);
        var uploaded = await UploadAsync(data, "scan.png");

        var content = (await _sut.GetContentAsync(uploaded.Value.Id)).Value;

        content.Data.ShouldBe(data);
        content.ContentType.ShouldBe("image/png");
        (await _sut.GetContentAsync(Guid.NewGuid())).Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Delete_removes_image_then_returns_not_found()
    {
        var uploaded = await UploadAsync(TestImages.Jpeg(), "a.jpg");

        (await _sut.DeleteAsync(uploaded.Value.Id)).IsSuccess.ShouldBeTrue();

        (await _sut.GetContentAsync(uploaded.Value.Id)).Error!.Type.ShouldBe(ErrorType.NotFound);
        (await _sut.DeleteAsync(uploaded.Value.Id)).Error!.Type.ShouldBe(ErrorType.NotFound);
    }
}
