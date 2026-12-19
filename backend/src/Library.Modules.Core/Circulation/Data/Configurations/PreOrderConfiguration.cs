using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Modules.Core.Circulation.Data.Configurations;

public class PreOrderConfiguration : IEntityTypeConfiguration<PreOrder>
{
    public void Configure(EntityTypeBuilder<PreOrder> builder)
    {
        builder.ToTable("PreOrders");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Property(p => p.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(PreOrderStatus.Waiting);

        builder.Property(p => p.RowVersion).IsRowVersion();

        builder.HasIndex(p => new { p.EventBookId, p.Status, p.CreatedAt });
        builder.HasIndex(p => new { p.AccountId, p.BookId, p.Status });

        builder.ToTable("PreOrders", t =>
        {
            t.HasCheckConstraint("CK_PreOrders_Status", "\"Status\" IN ('Waiting', 'Converted', 'Cancelled', 'Expired')");
        });
    }
}

