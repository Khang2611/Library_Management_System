using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Circulation.Data.Configurations;

public class BookLaunchEventConfiguration : IEntityTypeConfiguration<BookLaunchEvent>
{
    public void Configure(EntityTypeBuilder<BookLaunchEvent> builder)
    {
        builder.ToTable("BookLaunchEvents");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(2000);

        builder.Property(e => e.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(BookLaunchEventStatus.Draft);

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(e => e.RowVersion).IsRowVersion();

        builder.ToTable("BookLaunchEvents", t =>
        {
            t.HasCheckConstraint("CK_BookLaunchEvents_Status", "\"Status\" IN ('Draft', 'Published', 'Closed', 'Cancelled')");
            t.HasCheckConstraint("CK_BookLaunchEvents_TimeRange", "\"StartAt\" IS NULL OR \"EndAt\" IS NULL OR \"EndAt\" > \"StartAt\"");
        });

        builder.HasMany(e => e.Books)
            .WithOne(eb => eb.Event)
            .HasForeignKey(eb => eb.EventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

