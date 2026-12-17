using InsuranceApp.Api.Extensions;
using InsuranceApp.Application.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace InsuranceApp.Api.Controllers;

public sealed class UploadImageForm
{
    /// <summary>JPG, JPEG or PNG image, at most 5 MB.</summary>
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

[ApiController]
[Authorize]
[Tags("Images")]
public sealed class ImagesController(IImageService images) : ControllerBase
{
    /// <summary>Upload an image for an application.</summary>
    /// <remarks>
    /// Send multipart/form-data with the file in the field <c>file</c>. JPG, JPEG and PNG only, at most 5 MB.
    /// The type is checked from the file content (magic bytes), and the extension must match it.
    /// The image is stored in PostgreSQL (bytea).
    /// </remarks>
    [HttpPost("api/applications/{id:guid}/images")]
    [Consumes("multipart/form-data")]
    [Produces("application/json")]
    [RequestSizeLimit(ImageRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageRules.MaxRequestBytes)]
    [RejectLargeRequest(ImageRules.MaxRequestBytes)]
    [ProducesResponseType<ImageResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> Upload(Guid id, [FromForm] UploadImageForm form, CancellationToken ct)
    {
        var file = form.File;
        await using var stream = file?.OpenReadStream();

        var result = await images.UploadAsync(id, file?.FileName, file?.Length ?? 0, stream, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetContent), new { imageId = result.Value.Id }, result.Value)
            : this.ToProblem(result.Error!);
    }

    /// <summary>List image metadata of an application.</summary>
    /// <remarks>Returns { "data": [...] }. Image bytes are not included; use GET /api/images/{imageId}.</remarks>
    [HttpGet("api/applications/{id:guid}/images")]
    [Produces("application/json")]
    [ProducesResponseType<ListResponse<ImageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid id, CancellationToken ct)
    {
        var result = await images.ListAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>Get the original image content.</summary>
    /// <remarks>Response body is the image itself, with its own content type (image/jpeg or image/png).</remarks>
    [HttpGet("api/images/{imageId:guid}")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "image/jpeg", "image/png")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetContent(Guid imageId, CancellationToken ct)
    {
        var result = await images.GetContentAsync(imageId, ct);
        if (!result.IsSuccess) return this.ToProblem(result.Error!);

        var content = result.Value;
        Response.Headers.ContentDisposition =
            new ContentDispositionHeaderValue("inline") { FileNameStar = content.FileName }.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, max-age=300";
        return File(content.Data, content.ContentType);
    }

    /// <summary>Delete an image.</summary>
    [HttpDelete("api/images/{imageId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Delete(Guid imageId, CancellationToken ct)
    {
        var result = await images.DeleteAsync(imageId, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }
}
