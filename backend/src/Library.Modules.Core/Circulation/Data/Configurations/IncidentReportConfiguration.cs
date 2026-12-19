using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Library.Modules.Core.Circulation.Data.Configurations;

public class IncidentReportConfiguration : IEntityTypeConfiguration<IncidentReport>
{
    private static readonly JsonSerializerOptions JsonOpts = new();

    public void Configure(EntityTypeBuilder<IncidentReport> builder)
    {
        builder.ToTable("IncidentReports", t =>
        {
            t.HasCheckConstraint("CK_IncidentReports_Status", "\"Status\" IN ('Pending', 'Approved', 'Rejected')");
            t.HasCheckConstraint("CK_IncidentReports_IncidentType", "\"IncidentType\" IN ('Lost', 'Damaged')");
        });

        builder.HasKey(r => r.Id);

        builder.Property(r => r.IncidentType)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(r => r.Description)
            .HasMaxLength(1000)
            .IsRequired();

        builder.Property(r => r.RejectReason)
            .HasMaxLength(500);

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(IncidentReportStatus.Pending);

        builder.Property(r => r.CreatedAt)
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        var urlConverter = new ValueConverter<List<string>, string>(
            v => JsonSerializer.Serialize(v ?? new List<string>(), JsonOpts),
            v => string.IsNullOrWhiteSpace(v)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(v, JsonOpts) ?? new List<string>());

        var urlComparer = new ValueComparer<List<string>>(
            (c1, c2) => (c1 ?? new List<string>()).SequenceEqual(c2 ?? new List<string>()),
            c => (c ?? new List<string>()).Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => (c ?? new List<string>()).ToList());

        builder.Property(r => r.EvidenceUrls)
            .HasConversion(urlConverter)
            .Metadata.SetValueComparer(urlComparer);

        builder.HasIndex(r => new { r.LoanSlipDetailId, r.Status });

        builder.HasOne(r => r.LoanSlipDetail)
            .WithMany()
            .HasForeignKey(r => r.LoanSlipDetailId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

