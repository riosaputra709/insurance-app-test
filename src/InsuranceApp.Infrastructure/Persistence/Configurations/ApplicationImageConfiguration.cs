using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InsuranceApp.Infrastructure.Persistence.Configurations;

public class ApplicationImageConfiguration : IEntityTypeConfiguration<ApplicationImage>
{
    public void Configure(EntityTypeBuilder<ApplicationImage> b)
    {
        b.ToTable("application_images");
        b.HasKey(x => x.Id);

        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ImageData).HasColumnType("bytea").IsRequired();

        b.HasIndex(x => x.ApplicationId);
    }
}
