using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Policy.Data.Configurations;

public class PolicyVersionConfiguration : IEntityTypeConfiguration<PolicyVersion>
{
    public void Configure(EntityTypeBuilder<PolicyVersion> builder)
    {
        builder.ToTable("PolicyVersions", t =>
        {
            t.HasCheckConstraint("CK_PolicyVersions_Status", "\"Status\" IN ('Draft', 'Scheduled', 'Cancelled')");
            t.HasCheckConstraint("CK_PolicyVersions_MaxActiveLoans", "\"MaxActiveLoans\" BETWEEN 1 AND 20");
            t.HasCheckConstraint("CK_PolicyVersions_MaxRenewals", "\"MaxRenewals\" BETWEEN 0 AND 10");
            t.HasCheckConstraint("CK_PolicyVersions_RenewalExtensionDays", "\"RenewalExtensionDays\" BETWEEN 1 AND 60");
            t.HasCheckConstraint("CK_PolicyVersions_StandardLoanDays", "\"StandardLoanDays\" BETWEEN 1 AND 90");
            t.HasCheckConstraint("CK_PolicyVersions_MaxActiveReservations", "\"MaxActiveReservations\" BETWEEN 1 AND 20");
            t.HasCheckConstraint("CK_PolicyVersions_ReservationHoldHours", "\"ReservationHoldHours\" BETWEEN 1 AND 168");
            t.HasCheckConstraint("CK_PolicyVersions_ReservationHandoverHoldHours", "\"ReservationHandoverHoldHours\" BETWEEN 1 AND 336");
            t.HasCheckConstraint("CK_PolicyVersions_FineDailyRate", "\"FineDailyRate\" > 0 AND \"FineDailyRate\" <= 1000000");
            t.HasCheckConstraint("CK_PolicyVersions_FineCapMultiplier", "\"FineCapMultiplier\" >= 1.0 AND \"FineCapMultiplier\" <= 5.0");
            t.HasCheckConstraint("CK_PolicyVersions_FinePaymentDueDays", "\"FinePaymentDueDays\" BETWEEN 1 AND 60");
            t.HasCheckConstraint("CK_PolicyVersions_FineGraceDays", "\"FineGraceDays\" BETWEEN 0 AND 30");
            t.HasCheckConstraint("CK_PolicyVersions_DueSoonRemindDays", "\"DueSoonRemindDays\" BETWEEN 1 AND 14");
        });

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(p => p.FineDailyRate).HasPrecision(18, 2);
        builder.Property(p => p.FineCapMultiplier).HasPrecision(18, 2);

        builder.Property(p => p.Reason).HasMaxLength(500).IsRequired();
        builder.Property(p => p.CancelReason).HasMaxLength(500);
        builder.Property(p => p.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

        builder.Property(p => p.RowVersion).IsRowVersion();

        builder.HasIndex(p => p.VersionNumber)
            .IsUnique()
            .HasDatabaseName("IX_PolicyVersions_VersionNumber");

        builder.HasIndex(p => p.EffectiveFrom)
            .HasDatabaseName("IX_PolicyVersions_EffectiveFrom");

        builder.HasIndex(p => p.EffectiveFrom)
            .IsUnique()
            .HasFilter("\"Status\" = 'Scheduled'")
            .HasDatabaseName("IX_PolicyVersions_EffectiveFrom_Scheduled");
    }
}

