using InsuranceApp.Application.Abstractions;
using InsuranceApp.Application.Common;
using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InsuranceApp.Application.Images;

public sealed record ImageResponse(
    Guid Id,
    Guid ApplicationId,
    string FileName,
    string ContentType,
    long FileSize,
    DateTime CreatedAt);

public sealed record ListResponse<T>(IReadOnlyList<T> Data);

public sealed record ImageContent(byte[] Data, string ContentType, string FileName);

public interface IImageService
{
    /// <param name="fileName">Original file name from the client.</param>
    /// <param name="length">Declared file length in bytes.</param>
    /// <param name="content">File content stream.</param>
    Task<Result<ImageResponse>> UploadAsync(Guid applicationId, string? fileName, long length, Stream? content,
        CancellationToken ct = default);

    Task<Result<ListResponse<ImageResponse>>> ListAsync(Guid applicationId, CancellationToken ct = default);
    Task<Result<ImageContent>> GetContentAsync(Guid imageId, CancellationToken ct = default);
    Task<Result> DeleteAsync(Guid imageId, CancellationToken ct = default);
}

public sealed class ImageService(IAppDbContext db, TimeProvider clock, ILogger<ImageService> logger) : IImageService
{
    private static Error ApplicationNotFound(Guid id) => Error.NotFound($"Application '{id}' was not found.");
    private static Error ImageNotFound(Guid id) => Error.NotFound($"Image '{id}' was not found.");

    private static readonly string AllowedList = string.Join(", ", ImageFormatDetector.AllowedExtensions);

    public async Task<Result<ImageResponse>> UploadAsync(Guid applicationId, string? fileName, long length,
        Stream? content, CancellationToken ct = default)
    {
        if (!await db.Applications.AnyAsync(a => a.Id == applicationId, ct))
            return ApplicationNotFound(applicationId);

        if (content is null || length <= 0)
            return Error.Validation("file", "A non-empty file is required in the 'file' field.");

        if (length > ImageRules.MaxFileBytes)
            return Error.PayloadTooLarge($"The file is larger than {ImageRules.MaxFileBytes / (1024 * 1024)} MB.");

        var safeName = SanitizeFileName(fileName);
        var extension = Path.GetExtension(safeName).ToLowerInvariant();
        if (!ImageFormatDetector.AllowedExtensions.Contains(extension))
            return Error.Validation("file", $"Only {AllowedList} files are allowed.");

        // Read at most one byte more than the limit, so a wrong declared length cannot bypass it.
        var data = await ReadLimitedAsync(content, ImageRules.MaxFileBytes + 1, ct);
        if (data.LongLength > ImageRules.MaxFileBytes)
            return Error.PayloadTooLarge($"The file is larger than {ImageRules.MaxFileBytes / (1024 * 1024)} MB.");
        if (data.Length == 0)
            return Error.Validation("file", "A non-empty file is required in the 'file' field.");

        var format = ImageFormatDetector.Detect(data);
        if (format is null)
            return Error.Validation("file", "The file content is not a valid JPG or PNG image.");
        if (!format.Extensions.Contains(extension))
            return Error.Validation("file", $"The file extension '{extension}' does not match its content ({format.ContentType}).");

        var image = new ApplicationImage(applicationId, safeName, format.ContentType, data, clock.GetUtcNow().UtcDateTime);
        db.ApplicationImages.Add(image);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Image {ImageId} ({ContentType}, {Size} bytes) uploaded for application {ApplicationId}",
            image.Id, image.ContentType, image.FileSize, applicationId);

        return ToResponse(image);
    }

    public async Task<Result<ListResponse<ImageResponse>>> ListAsync(Guid applicationId, CancellationToken ct = default)
    {
        if (!await db.Applications.AnyAsync(a => a.Id == applicationId, ct))
            return ApplicationNotFound(applicationId);

        // Projection: metadata only, the bytea column is not read.
        var images = await db.ApplicationImages.AsNoTracking()
            .Where(i => i.ApplicationId == applicationId)
            .OrderBy(i => i.CreatedAt).ThenBy(i => i.Id)
            .Select(i => new ImageResponse(i.Id, i.ApplicationId, i.FileName, i.ContentType, i.FileSize, i.CreatedAt))
            .ToListAsync(ct);

        return new ListResponse<ImageResponse>(images);
    }

    public async Task<Result<ImageContent>> GetContentAsync(Guid imageId, CancellationToken ct = default)
    {
        var image = await db.ApplicationImages.AsNoTracking()
            .Where(i => i.Id == imageId)
            .Select(i => new ImageContent(i.ImageData, i.ContentType, i.FileName))
            .SingleOrDefaultAsync(ct);

        return image is null ? ImageNotFound(imageId) : image;
    }

    public async Task<Result> DeleteAsync(Guid imageId, CancellationToken ct = default)
    {
        var image = await db.ApplicationImages.FindAsync([imageId], ct);
        if (image is null) return ImageNotFound(imageId);

        db.ApplicationImages.Remove(image);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Image {ImageId} of application {ApplicationId} deleted", imageId, image.ApplicationId);
        return Result.Success();
    }

    private static ImageResponse ToResponse(ApplicationImage i) =>
        new(i.Id, i.ApplicationId, i.FileName, i.ContentType, i.FileSize, i.CreatedAt);

    /// <summary>Keeps only the file name part, without path or control characters, at most 255 characters.</summary>
    internal static string SanitizeFileName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0) name = "image";
        if (name.Length > ImageRules.FileNameMaxLength)
        {
            var ext = Path.GetExtension(name);
            name = name[..(ImageRules.FileNameMaxLength - ext.Length)] + ext;
        }
        return name;
    }

    private static async Task<byte[]> ReadLimitedAsync(Stream source, long maxBytes, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length >= maxBytes) break;
        }
        return buffer.ToArray();
    }
}
