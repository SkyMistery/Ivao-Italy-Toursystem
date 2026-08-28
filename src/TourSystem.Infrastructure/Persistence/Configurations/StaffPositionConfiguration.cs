using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class StaffPositionConfiguration : IEntityTypeConfiguration<StaffPosition>
{
    public void Configure(EntityTypeBuilder<StaffPosition> builder)
    {
        builder.ToTable("staff_position");
        builder.HasKey(x => new { x.Vid, x.PositionCode });

        builder.Property(x => x.Vid).HasColumnName("vid");
        builder.Property(x => x.PositionCode).HasColumnName("position_code").HasMaxLength(32);
        builder.Property(x => x.SeenAt).HasColumnName("seen_at").HasColumnType("datetime(3)");
    }
}
