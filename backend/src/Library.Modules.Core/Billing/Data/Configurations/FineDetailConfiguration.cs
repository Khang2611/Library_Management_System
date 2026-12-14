using Library.Modules.Core.Billing.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Billing.Data.Configurations;

public class FineDetailConfiguration : IEntityTypeConfiguration<FineDetail>
{
    public void Configure(EntityTypeBuilder<FineDetail> builder)
    {
        builder.ToTable("FineDetails", t =>
        {
            t.HasCheckConstraint("CK_FineDetails_OverdueDays", "\"OverdueDays\" > 0");
            t.HasCheckConstraint("CK_FineDetails_CalculatedAmount", "\"CalculatedAmount\" > 0");
            t.HasCheckConstraint("CK_FineDetails_DailyRateSnapshot", "\"DailyRateSnapshot\" > 0");
            t.HasCheckConstraint("CK_FineDetails_CapMultiplierSnapshot", "\"CapMultiplierSnapshot\" > 0");
            t.HasCheckConstraint("CK_FineDetails_CapReduction", "\"CapReduction\" >= 0");
            t.HasCheckConstraint("CK_FineDetails_FloorAdjustment", "\"FloorAdjustment\" >= 0");
            t.HasCheckConstraint("CK_FineDetails_FineType", "\"FineType\" IN ('Overdue', 'Compensation', 'Other')");
        });

        builder.HasKey(d => d.Id);

        builder.Property(d => d.FineType)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(d => d.BookTitleSnapshot).HasMaxLength(300);
        builder.Property(d => d.BarcodeSnapshot).HasMaxLength(50);

        builder.Property(d => d.BookValueSnapshot).HasPrecision(18, 2);
        builder.Property(d => d.DailyRateSnapshot).HasPrecision(18, 2);
        builder.Property(d => d.CapMultiplierSnapshot).HasPrecision(5, 2);
        builder.Property(d => d.CapReduction).HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(d => d.FloorAdjustment).HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(d => d.CalculatedAmount).HasPrecision(18, 2);
        builder.Property(d => d.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.HasIndex(d => d.FineId)
            .HasDatabaseName("IX_FineDetails_FineId");

        // Single-table PostgreSQL partial unique index preventing concurrent duplicate overdue fines
        builder.HasIndex(d => d.LoanSlipDetailId)
            .HasDatabaseName("IX_FineDetails_LoanSlipDetailId_ActiveOverdue")
            .IsUnique()
            .HasFilter("\"IsActive\" = true AND \"FineType\" = 'Overdue'");
    }
}
