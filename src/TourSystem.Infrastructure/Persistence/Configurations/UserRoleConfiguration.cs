using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_role");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Vid).HasColumnName("vid");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.Role).HasColumnName("role").HasMaxLength(32);
        builder.Property(x => x.Source).HasColumnName("source").HasMaxLength(16);
        builder.Property(x => x.SourceRef).HasColumnName("source_ref").HasMaxLength(32);
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(255);
        builder.Property(x => x.GrantedBy).HasColumnName("granted_by");
        builder.Property(x => x.GrantedAt).HasColumnName("granted_at").HasColumnType("datetime(3)");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("datetime(3)");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("datetime(3)");

        // Colonna generata STORED: la calcola il server, noi non la scriviamo mai.
        builder.Property(x => x.ActiveKey)
            .HasColumnName("active_key")
            .HasMaxLength(64)
            .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(x => x.ActiveKey).IsUnique().HasDatabaseName("uq_role_active");
    }
}
