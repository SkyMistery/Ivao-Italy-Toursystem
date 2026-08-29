using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Pireps;

namespace TourSystem.Infrastructure.Persistence.Configurations.Pireps;

internal sealed class ReasonCodeConfiguration : IEntityTypeConfiguration<ReasonCode>
{
    public void Configure(EntityTypeBuilder<ReasonCode> builder)
    {
        builder.ToTable("reason_code");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(48);
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.Category).HasColumnName("category").HasMaxLength(32);
        builder.Property(x => x.LabelIt).HasColumnName("label_it").HasMaxLength(190);
        builder.Property(x => x.LabelEn).HasColumnName("label_en").HasMaxLength(190);
        builder.Property(x => x.DefaultSeverity).HasColumnName("default_severity").HasMaxLength(8);
        builder.Property(x => x.IsMapped).HasColumnName("is_mapped");
        builder.Property(x => x.IsActive).HasColumnName("is_active");

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("uq_rc_code");
    }
}

internal sealed class PilotRecordConfiguration : IEntityTypeConfiguration<PilotRecord>
{
    public void Configure(EntityTypeBuilder<PilotRecord> builder)
    {
        builder.ToTable("pilot_record");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.PilotVid).HasColumnName("pilot_vid");
        builder.Property(x => x.OccurredOn).HasColumnName("occurred_on").HasColumnType("date");
        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.PirepId).HasColumnName("pirep_id");
        builder.Property(x => x.Severity).HasColumnName("severity").HasMaxLength(14);
        builder.Property(x => x.SuggestedSeverity).HasColumnName("suggested_severity").HasMaxLength(14);
        builder.Property(x => x.DeviationReason).HasColumnName("deviation_reason").HasMaxLength(500);
        builder.Property(x => x.Note).HasColumnName("note").HasColumnType("text");
        builder.Property(x => x.ExpiresOn).HasColumnName("expires_on").HasColumnType("date");
        builder.Property(x => x.PrunedAt).HasColumnName("pruned_at").HasColumnType("datetime(3)");
        builder.Property(x => x.IsImported).HasColumnName("is_imported");
        builder.Property(x => x.CreatedByVid).HasColumnName("created_by_vid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(3)");
    }
}

internal sealed class PilotRecordReasonConfiguration : IEntityTypeConfiguration<PilotRecordReason>
{
    public void Configure(EntityTypeBuilder<PilotRecordReason> builder)
    {
        builder.ToTable("pilot_record_reason");
        builder.HasKey(x => new { x.RecordId, x.ReasonCode });

        builder.Property(x => x.RecordId).HasColumnName("record_id");
        builder.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(48);
    }
}
