using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Warehouse.Domain.Models;

namespace Warehouse.Infrastructure.Db.ModelsConfiguration;

public class BalanceEntityConfiguration : IEntityTypeConfiguration<BalanceEntity>
{
    public void Configure(EntityTypeBuilder<BalanceEntity> builder)
    {
        builder.HasIndex(nameof(BalanceEntity.WarehouseId), nameof(BalanceEntity.ResourceId), nameof(BalanceEntity.UnitId)).IsUnique();
        builder.HasIndex(x => x.WarehouseId);
        builder.ToTable(x => x.HasCheckConstraint("ValidQuantity", "\"Quantity\" > 0"));
        builder.HasOne(e => e.Warehouse).WithMany().HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}
