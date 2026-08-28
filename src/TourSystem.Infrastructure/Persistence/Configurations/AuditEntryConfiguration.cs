using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_log");

        // (id, at) come nello schema: 'at' nella PK rende la tabella
        // partizionabile per data senza migrare nulla.
        builder.HasKey(x => new { x.Id, x.At });

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(x => x.At).HasColumnName("at").HasColumnType("datetime(3)");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.ActorVid).HasColumnName("actor_vid");
        builder.Property(x => x.Entity).HasColumnName("entity").HasMaxLength(48);
        builder.Property(x => x.EntityId).HasColumnName("entity_id");
        builder.Property(x => x.Action).HasColumnName("action").HasMaxLength(32);
        builder.Property(x => x.BeforeJson).HasColumnName("before_json").HasColumnType("longtext");
        builder.Property(x => x.AfterJson).HasColumnName("after_json").HasColumnType("longtext");
        builder.Property(x => x.Ip).HasColumnName("ip").HasColumnType("varbinary(16)");
    }
}
