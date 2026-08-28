using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("app_user");
        builder.HasKey(x => x.Vid);

        // Il VID arriva da IVAO: il database non lo genera.
        builder.Property(x => x.Vid).HasColumnName("vid").ValueGeneratedNever();
        builder.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(80);
        builder.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(80);
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(190);
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.PreferredLang).HasColumnName("preferred_lang").HasMaxLength(5);
        builder.Property(x => x.LastLoginAt).HasColumnName("last_login_at").HasColumnType("datetime(3)");
        builder.Property(x => x.SyncedAt).HasColumnName("synced_at").HasColumnType("datetime(3)");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(3)");
    }
}
