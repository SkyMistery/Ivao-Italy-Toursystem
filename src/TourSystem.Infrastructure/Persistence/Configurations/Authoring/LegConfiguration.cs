using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Infrastructure.Persistence.Configurations.Authoring;

internal sealed class RotationConfiguration : IEntityTypeConfiguration<Rotation>
{
    public void Configure(EntityTypeBuilder<Rotation> builder)
    {
        builder.ToTable("rotation");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.Seq).HasColumnName("seq");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.DescriptionI18nJson)
            .HasColumnName("description_i18n_json").HasColumnType("longtext");

        builder.HasIndex(x => new { x.TourId, x.Seq }).IsUnique().HasDatabaseName("uq_rot");
    }
}

internal sealed class LegConfiguration : IEntityTypeConfiguration<Leg>
{
    public void Configure(EntityTypeBuilder<Leg> builder)
    {
        builder.ToTable("leg");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.TourKind).HasColumnName("tour_kind").HasMaxLength(10);
        builder.Property(x => x.RotationId).HasColumnName("rotation_id");
        builder.Property(x => x.LegNo).HasColumnName("leg_no");
        builder.Property(x => x.SeqInRotation).HasColumnName("seq_in_rotation");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(160);
        builder.Property(x => x.DepIcao).HasColumnName("dep_icao").HasColumnType("char(4)");
        builder.Property(x => x.ArrIcao).HasColumnName("arr_icao").HasColumnType("char(4)");
        builder.Property(x => x.PrescribedRoute).HasColumnName("prescribed_route").HasColumnType("text");
        builder.Property(x => x.DistanceNm).HasColumnName("distance_nm").HasPrecision(7, 1);
        builder.Property(x => x.WindowFrom).HasColumnName("window_from").HasColumnType("datetime(3)");
        builder.Property(x => x.WindowTo).HasColumnName("window_to").HasColumnType("datetime(3)");
        builder.Property(x => x.EventId).HasColumnName("event_id");
        builder.Property(x => x.RulesetId).HasColumnName("ruleset_id");
        builder.Property(x => x.Points).HasColumnName("points");
        builder.Property(x => x.Notes).HasColumnName("notes").HasColumnType("text");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.RowVersion).HasColumnName("row_version").IsConcurrencyToken();

        builder.HasIndex(x => new { x.TourId, x.LegNo }).IsUnique().HasDatabaseName("uq_leg_no");
    }
}

internal sealed class LegAircraftConfiguration : IEntityTypeConfiguration<LegAircraft>
{
    public void Configure(EntityTypeBuilder<LegAircraft> builder)
    {
        builder.ToTable("leg_aircraft");
        builder.HasKey(x => new { x.LegId, x.Kind, x.Value });

        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(8);
        builder.Property(x => x.Value).HasColumnName("value").HasMaxLength(16);
        builder.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(6);
    }
}

internal sealed class LegCallsignRuleConfiguration : IEntityTypeConfiguration<LegCallsignRule>
{
    public void Configure(EntityTypeBuilder<LegCallsignRule> builder)
    {
        builder.ToTable("leg_callsign_rule");
        builder.HasKey(x => new { x.LegId, x.Pattern, x.Mode });

        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.Pattern).HasColumnName("pattern").HasMaxLength(32);
        builder.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(6);
    }
}

internal sealed class LegRuleConfiguration : IEntityTypeConfiguration<LegRule>
{
    public void Configure(EntityTypeBuilder<LegRule> builder)
    {
        builder.ToTable("leg_rule");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.Template).HasColumnName("template").HasMaxLength(48);
        builder.Property(x => x.ParamsJson).HasColumnName("params_json").HasColumnType("longtext");
        builder.Property(x => x.Severity).HasColumnName("severity").HasMaxLength(8);
        builder.Property(x => x.OnDiversion).HasColumnName("on_diversion").HasMaxLength(8);
        builder.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(48);
        builder.Property(x => x.TextI18nJson).HasColumnName("text_i18n_json").HasColumnType("longtext");
    }
}

internal sealed class LegManoeuvreConfiguration : IEntityTypeConfiguration<LegManoeuvre>
{
    public void Configure(EntityTypeBuilder<LegManoeuvre> builder)
    {
        builder.ToTable("leg_manoeuvre");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.Seq).HasColumnName("seq");
        builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(24);
        builder.Property(x => x.AirportIcao).HasColumnName("airport_icao").HasColumnType("char(4)");
        builder.Property(x => x.Runway).HasColumnName("runway").HasMaxLength(6);
        builder.Property(x => x.ApproachKind).HasColumnName("approach_kind").HasMaxLength(12);
        builder.Property(x => x.Count).HasColumnName("count");
        builder.Property(x => x.Severity).HasColumnName("severity").HasMaxLength(8);

        builder.HasIndex(x => new { x.LegId, x.Seq }).IsUnique().HasDatabaseName("uq_lm");
    }
}
