namespace InsuranceApp.Domain.Entities;

public class ApplicationImage
{
    private ApplicationImage() { } // EF Core

    public ApplicationImage(Guid applicationId, string fileName, string contentType, byte[] imageData, DateTime nowUtc)
    {
        Id = Guid.NewGuid();
        ApplicationId = applicationId;
        FileName = fileName;
        ContentType = contentType;
        ImageData = imageData;
        FileSize = imageData.LongLength;
        CreatedAt = nowUtc;
    }

    public Guid Id { get; private set; }
    public Guid ApplicationId { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long FileSize { get; private set; }
    public byte[] ImageData { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    public InsuranceApplication Application { get; private set; } = null!;
}
