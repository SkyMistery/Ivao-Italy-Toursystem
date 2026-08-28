using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Infrastructure.Persistence.Configurations.Authoring;

internal sealed class LegAmendmentConfiguration : IEntityTypeConfiguration<LegAmendment>
{
    public void Configure(EntityTypeBuilder<LegAmendment> builder)
    {
        builder.ToTable("leg_amendment");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.BeforeJson).HasColumnName("before_json").HasColumnType("longtext");
        builder.Property(x => x.AfterJson).HasColumnName("after_json").HasColumnType("longtext");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.AppliedBy).HasColumnName("applied_by");
        builder.Property(x => x.AppliedAt).HasColumnName("applied_at").HasColumnType("datetime(3)");
    }
}
