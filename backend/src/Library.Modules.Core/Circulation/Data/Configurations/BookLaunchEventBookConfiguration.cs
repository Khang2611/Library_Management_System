using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Circulation.Data.Configurations;

public class BookLaunchEventBookConfiguration : IEntityTypeConfiguration<BookLaunchEventBook>
{
    public void Configure(EntityTypeBuilder<BookLaunchEventBook> builder)
    {
        builder.ToTable("BookLaunchEventBooks");
        builder.HasKey(eb => eb.Id);

        builder.Property(eb => eb.MaxPreOrders).IsRequired();
        builder.Property(eb => eb.CurrentPreOrders).HasDefaultValue(0);

        builder.HasIndex(eb => new { eb.EventId, eb.BookId }).IsUnique();

        builder.ToTable("BookLaunchEventBooks", t =>
        {
            t.HasCheckConstraint("CK_BookLaunchEventBooks_MaxPreOrders", "\"MaxPreOrders\" > 0");
            t.HasCheckConstraint("CK_BookLaunchEventBooks_CurrentPreOrders", "\"CurrentPreOrders\" >= 0 AND \"CurrentPreOrders\" <= \"MaxPreOrders\"");
        });

        builder.HasMany(eb => eb.PreOrders)
            .WithOne(p => p.EventBook)
            .HasForeignKey(p => p.EventBookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

