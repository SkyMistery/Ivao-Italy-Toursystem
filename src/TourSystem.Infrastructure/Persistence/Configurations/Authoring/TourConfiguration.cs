using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Infrastructure.Persistence.Configurations.Authoring;

internal sealed class TourConfiguration : IEntityTypeConfiguration<Tour>
{
    public void Configure(EntityTypeBuilder<Tour> builder)
    {
        builder.ToTable("tour");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.SeasonId).HasColumnName("season_id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(120);
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(160);
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(16);

        builder.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10);
        builder.Property(x => x.ParentTourId).HasColumnName("parent_tour_id");
        builder.Property(x => x.RequiredSubtours).HasColumnName("required_subtours");

        builder.Property(x => x.LegOrder).HasColumnName("leg_order").HasMaxLength(12);
        builder.Property(x => x.LegChaining).HasColumnName("leg_chaining").HasMaxLength(12);
        builder.Property(x => x.CompletionMode).HasColumnName("completion_mode").HasMaxLength(8);
        builder.Property(x => x.RequiredLegs).HasColumnName("required_legs");
        builder.Property(x => x.RequiredNm).HasColumnName("required_nm");
        builder.Property(x => x.GenerationMode).HasColumnName("generation_mode").HasMaxLength(12);

        builder.Property(x => x.RotationOrder).HasColumnName("rotation_order").HasMaxLength(12);
        builder.Property(x => x.RotationAtomicity).HasColumnName("rotation_atomicity").HasMaxLength(12);
        builder.Property(x => x.WithinRotationOrder).HasColumnName("within_rotation_order").HasMaxLength(12);
        builder.Property(x => x.StartAtHub).HasColumnName("start_at_hub");
        builder.Property(x => x.ReturnToHub).HasColumnName("return_to_hub");
        builder.Property(x => x.MaxRotationSpanHours).HasColumnName("max_rotation_span_hours");
        builder.Property(x => x.DailyLimitsJson).HasColumnName("daily_limits_json").HasColumnType("longtext");
        builder.Property(x => x.RejectGraceMinutes).HasColumnName("reject_grace_minutes");

        builder.Property(x => x.AllowDiversion).HasColumnName("allow_diversion");
        builder.Property(x => x.DiversionMaxGapHours).HasColumnName("diversion_max_gap_hours");

        builder.Property(x => x.ReportDeadlineDays).HasColumnName("report_deadline_days");
        builder.Property(x => x.ReportDeadlineMode).HasColumnName("report_deadline_mode").HasMaxLength(8);
        builder.Property(x => x.EndSeasonId).HasColumnName("end_season_id");
        builder.Property(x => x.RetentionMonths).HasColumnName("retention_months");

        builder.Property(x => x.StartsOn).HasColumnName("starts_on").HasColumnType("date");
        builder.Property(x => x.EndsOn).HasColumnName("ends_on").HasColumnType("date");
        builder.Property(x => x.PublishAt).HasColumnName("publish_at").HasColumnType("datetime(3)");
        builder.Property(x => x.BannerPath).HasColumnName("banner_path").HasMaxLength(255);

        builder.Property(x => x.RulesetId).HasColumnName("ruleset_id");
        builder.Property(x => x.PinnedRulesetVersionId).HasColumnName("pinned_ruleset_version_id");
        builder.Property(x => x.ClonedFromTourId).HasColumnName("cloned_from_tour_id");

        builder.Property(x => x.CreatedBy).HasColumnName("created_by");
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at").HasColumnType("datetime(3)");
        builder.Property(x => x.PublishedBy).HasColumnName("published_by");
        builder.Property(x => x.PublishedAt).HasColumnName("published_at").HasColumnType("datetime(3)");

        // Concorrenza ottimistica su un contatore nostro, non su un rowversion
        // del server: MariaDB non ne ha uno, e un INT che incrementiamo noi e'
        // esattamente ciò che serve a far fallire il secondo salvataggio.
        builder.Property(x => x.RowVersion).HasColumnName("row_version").IsConcurrencyToken();

        builder.HasIndex(x => new { x.DivisionId, x.SeasonId, x.Slug })
            .IsUnique().HasDatabaseName("uq_tour_slug");

        // parent_kind e' generata STORED: la scrive il server, e serve alla FK
        // composita che obbliga il padre a essere un contenitore.
        builder.Ignore("ParentKind");
    }
}

internal sealed class TourTranslationConfiguration : IEntityTypeConfiguration<TourTranslation>
{
    public void Configure(EntityTypeBuilder<TourTranslation> builder)
    {
        builder.ToTable("tour_translation");
        builder.HasKey(x => new { x.TourId, x.Lang });

        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.Lang).HasColumnName("lang").HasMaxLength(5);
        builder.Property(x => x.Subtitle).HasColumnName("subtitle").HasMaxLength(255);
        builder.Property(x => x.DescriptionHtml).HasColumnName("description_html").HasColumnType("longtext");
        builder.Property(x => x.RulesHtml).HasColumnName("rules_html").HasColumnType("longtext");
        builder.Property(x => x.Version).HasColumnName("version");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime(3)");
    }
}

internal sealed class TourHubConfiguration : IEntityTypeConfiguration<TourHub>
{
    public void Configure(EntityTypeBuilder<TourHub> builder)
    {
        builder.ToTable("tour_hub");
        builder.HasKey(x => new { x.TourId, x.Icao });

        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.Icao).HasColumnName("icao").HasColumnType("char(4)");
    }
}

internal sealed class TourDefaultFleetConfiguration : IEntityTypeConfiguration<TourDefaultFleet>
{
    public void Configure(EntityTypeBuilder<TourDefaultFleet> builder)
    {
        builder.ToTable("tour_default_fleet");
        builder.HasKey(x => new { x.TourId, x.IcaoType });

        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.IcaoType).HasColumnName("icao_type").HasMaxLength(16);
    }
}

internal sealed class TourCallsignRuleConfiguration : IEntityTypeConfiguration<TourCallsignRule>
{
    public void Configure(EntityTypeBuilder<TourCallsignRule> builder)
    {
        builder.ToTable("tour_callsign_rule");
        builder.HasKey(x => new { x.TourId, x.Pattern, x.Mode });

        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.Pattern).HasColumnName("pattern").HasMaxLength(32);
        builder.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(6);
    }
}
