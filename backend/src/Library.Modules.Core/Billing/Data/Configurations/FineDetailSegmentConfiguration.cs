using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Billing.Data.Configurations;

public class FineDetailSegmentConfiguration : IEntityTypeConfiguration<FineDetailSegment>
{
    public void Configure(EntityTypeBuilder<FineDetailSegment> builder)
    {
        builder.ToTable("FineDetailSegments", t =>
        {
            t.HasCheckConstraint("CK_FineDetailSegments_Days", "\"Days\" > 0");
            t.HasCheckConstraint("CK_FineDetailSegments_DailyRate", "\"DailyRate\" > 0");
            t.HasCheckConstraint("CK_FineDetailSegments_Amount", "\"Amount\" >= 0");
        });

        builder.HasKey(s => s.Id);

        builder.Property(s => s.DailyRate).HasPrecision(18, 2);
        builder.Property(s => s.Amount).HasPrecision(18, 2);

        builder.HasIndex(s => s.FineDetailId)
            .HasDatabaseName("IX_FineDetailSegments_FineDetailId");

        builder.HasOne(s => s.FineDetail)
            .WithMany(d => d.Segments)
            .HasForeignKey(s => s.FineDetailId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

