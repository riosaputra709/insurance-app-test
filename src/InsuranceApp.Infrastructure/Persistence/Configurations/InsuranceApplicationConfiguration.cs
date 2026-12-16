using InsuranceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InsuranceApp.Infrastructure.Persistence.Configurations;

public class InsuranceApplicationConfiguration : IEntityTypeConfiguration<InsuranceApplication>
{
    public void Configure(EntityTypeBuilder<InsuranceApplication> b)
    {
        b.ToTable("insurance_applications");
        b.HasKey(x => x.Id);

        b.Property(x => x.ApplicationNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductCode).HasMaxLength(50).IsRequired();
        b.Property(x => x.Premium).HasPrecision(18, 2);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        b.HasIndex(x => x.ApplicationNumber).IsUnique();
        // Dashboard list: filter by status, order by created_at.
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasIndex(x => x.CreatedAt);

        b.HasMany(x => x.Images)
            .WithOne(x => x.Application)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
