using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class DivisionConfiguration : IEntityTypeConfiguration<Division>
{
    public void Configure(EntityTypeBuilder<Division> builder)
    {
        builder.ToTable("division");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(8);
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.Timezone).HasColumnName("timezone").HasMaxLength(64);
        builder.Property(x => x.SettingsJson).HasColumnName("settings_json").HasColumnType("longtext");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(3)");

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("uq_division_code");
    }
}
