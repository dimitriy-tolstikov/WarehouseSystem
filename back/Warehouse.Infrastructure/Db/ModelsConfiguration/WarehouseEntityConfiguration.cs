using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Warehouse.Domain.Models;

namespace Warehouse.Infrastructure.Db.ModelsConfiguration;

public class WarehouseEntityConfiguration : IEntityTypeConfiguration<WarehouseEntity>
{
    public void Configure(EntityTypeBuilder<WarehouseEntity> builder)
    {
        // Название уникально в пределах владельца склада: разные пользователи могут иметь
        // склады с одинаковыми названиями, один пользователь — нет.
        builder.HasIndex(e => new { e.OwnerUserId, e.Name }).IsUnique();

        builder.HasOne(e => e.Owner)
            .WithMany()
            .HasForeignKey(e => e.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
