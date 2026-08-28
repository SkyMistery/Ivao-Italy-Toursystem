using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Authoring;

namespace TourSystem.Infrastructure.Persistence.Configurations.Authoring;

internal sealed class SeasonConfiguration : IEntityTypeConfiguration<Season>
{
    public void Configure(EntityTypeBuilder<Season> builder)
    {
        builder.ToTable("season");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.Year).HasColumnName("year");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(16);
        builder.Property(x => x.CreatedBy).HasColumnName("created_by");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(3)");

        builder.HasIndex(x => new { x.DivisionId, x.Year }).IsUnique().HasDatabaseName("uq_season");
    }
}

internal sealed class TourCategoryConfiguration : IEntityTypeConfiguration<TourCategory>
{
    public void Configure(EntityTypeBuilder<TourCategory> builder)
    {
        builder.ToTable("tour_category");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(120);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order");
        builder.Property(x => x.Color).HasColumnName("color").HasMaxLength(16);
    }
}

internal sealed class RulesetConfiguration : IEntityTypeConfiguration<Ruleset>
{
    public void Configure(EntityTypeBuilder<Ruleset> builder)
    {
        builder.ToTable("ruleset");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(120);
        builder.Property(x => x.Scope).HasColumnName("scope").HasMaxLength(16);
        builder.Property(x => x.ParentId).HasColumnName("parent_id");
    }
}

internal sealed class RulesetVersionConfiguration : IEntityTypeConfiguration<RulesetVersion>
{
    public void Configure(EntityTypeBuilder<RulesetVersion> builder)
    {
        builder.ToTable("ruleset_version");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RulesetId).HasColumnName("ruleset_id");
        builder.Property(x => x.Version).HasColumnName("version");
        builder.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("longtext");
        builder.Property(x => x.PayloadSchemaVersion).HasColumnName("payload_schema_version");
        builder.Property(x => x.EffectiveFrom).HasColumnName("effective_from").HasColumnType("datetime(3)");
        builder.Property(x => x.IsCurrent).HasColumnName("is_current");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("datetime(3)");

        // current_key e' una colonna generata STORED: la calcola il server, e su
        // di essa poggia "una sola versione corrente per ruleset".
        builder.Ignore("CurrentKey");
    }
}
