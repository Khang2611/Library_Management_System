using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Billing.Data.Configurations;

public class FineConfiguration : IEntityTypeConfiguration<Fine>
{
    public void Configure(EntityTypeBuilder<Fine> builder)
    {
        builder.ToTable("Fines");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(f => f.IssuedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(f => f.FineType)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(f => f.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(FineStatus.Unpaid);

        builder.Property(f => f.Notes)
            .HasMaxLength(500);

        // Check constraints
        builder.ToTable("Fines", t =>
        {
            t.HasCheckConstraint("CK_Fines_Amount", "\"Amount\" > 0");
            t.HasCheckConstraint("CK_Fines_FineType", "\"FineType\" IN ('Overdue', 'Compensation', 'Other')");
            t.HasCheckConstraint("CK_Fines_Status", "\"Status\" IN ('Unpaid', 'PartiallyPaid', 'Paid', 'Cancelled')");
        });

        // Guard legacy / single-row overdue fines against duplicates when non-cancelled
        builder.HasIndex(f => f.LoanSlipDetailId)
            .HasDatabaseName("IX_Fines_LoanSlipDetailId_ActiveOverdue")
            .IsUnique()
            .HasFilter("\"LoanSlipDetailId\" IS NOT NULL AND \"FineType\" = 'Overdue' AND \"Status\" <> 'Cancelled'");

        // Within Billing context — Restrict để bảo toàn dữ liệu kế toán
        builder.HasMany(f => f.Payments)
            .WithOne(p => p.Fine)
            .HasForeignKey(p => p.FineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(f => f.Details)
            .WithOne(d => d.Fine)
            .HasForeignKey(d => d.FineId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
