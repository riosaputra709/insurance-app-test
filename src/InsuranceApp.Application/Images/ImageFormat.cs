namespace InsuranceApp.Application.Images;

public static class ImageRules
{
    public const long MaxFileBytes = 5 * 1024 * 1024; // 5 MB per image

    /// <summary>Whole multipart request limit: the file plus room for boundaries and headers.</summary>
    public const long MaxRequestBytes = MaxFileBytes + 64 * 1024;

    public const int FileNameMaxLength = 255;
}

public sealed record ImageFormat(string ContentType, IReadOnlyCollection<string> Extensions);

/// <summary>Detects the real image type from the first bytes of the file (magic numbers).</summary>
public static class ImageFormatDetector
{
    public static readonly ImageFormat Jpeg = new("image/jpeg", [".jpg", ".jpeg"]);
    public static readonly ImageFormat Png = new("image/png", [".png"]);

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static IReadOnlyCollection<string> AllowedExtensions { get; } =
        [.. Jpeg.Extensions, .. Png.Extensions];

    public static ImageFormat? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PngSignature)) return Png;
        if (header.StartsWith(JpegSignature)) return Jpeg;
        return null;
    }
}
