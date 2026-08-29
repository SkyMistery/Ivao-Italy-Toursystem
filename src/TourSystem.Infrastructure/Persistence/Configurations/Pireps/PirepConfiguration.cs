using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities.Pireps;

namespace TourSystem.Infrastructure.Persistence.Configurations.Pireps;

internal sealed class PirepConfiguration : IEntityTypeConfiguration<Pirep>
{
    public void Configure(EntityTypeBuilder<Pirep> builder)
    {
        builder.ToTable("pirep");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.DivisionId).HasColumnName("division_id");
        builder.Property(x => x.TourId).HasColumnName("tour_id");
        builder.Property(x => x.LegId).HasColumnName("leg_id");
        builder.Property(x => x.EventId).HasColumnName("event_id");
        builder.Property(x => x.RotationAttemptId).HasColumnName("rotation_attempt_id");
        builder.Property(x => x.PilotVid).HasColumnName("pilot_vid");
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(16);
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("datetime(3)");
        builder.Property(x => x.FlownDay).HasColumnName("flown_day").HasColumnType("date");
        builder.Property(x => x.MatchQuality).HasColumnName("match_quality").HasPrecision(5, 2);
        builder.Property(x => x.IsUnmatched).HasColumnName("is_unmatched");
        builder.Property(x => x.IsDiverted).HasColumnName("is_diverted");
        builder.Property(x => x.TofDeclared).HasColumnName("tof_declared").HasColumnType("datetime(3)");
        builder.Property(x => x.LdgDeclared).HasColumnName("ldg_declared").HasColumnType("datetime(3)");
        builder.Property(x => x.TofTracker).HasColumnName("tof_tracker").HasColumnType("datetime(3)");
        builder.Property(x => x.LdgTracker).HasColumnName("ldg_tracker").HasColumnType("datetime(3)");
        builder.Property(x => x.Notes).HasColumnName("notes").HasColumnType("text");
        builder.Property(x => x.AssignedToVid).HasColumnName("assigned_to_vid");
        builder.Property(x => x.AssignedAt).HasColumnName("assigned_at").HasColumnType("datetime(3)");
        builder.Property(x => x.LockExpiresAt).HasColumnName("lock_expires_at").HasColumnType("datetime(3)");
        builder.Property(x => x.LockToken).HasColumnName("lock_token");
        builder.Property(x => x.DecidedByVid).HasColumnName("decided_by_vid");
        builder.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("datetime(3)");
        builder.Property(x => x.DecisionComment).HasColumnName("decision_comment").HasColumnType("text");
        builder.Property(x => x.PointsAwarded).HasColumnName("points_awarded");
        builder.Property(x => x.PointsFormulaJson).HasColumnName("points_formula_json").HasColumnType("longtext");
        builder.Property(x => x.RulesetVersionId).HasColumnName("ruleset_version_id");
        builder.Property(x => x.FeedbackSentAt).HasColumnName("feedback_sent_at").HasColumnType("datetime(3)");
        builder.Property(x => x.RowVersion).HasColumnName("row_version").IsConcurrencyToken();

        // open_key e' una colonna generata STORED: la calcola il server, e su di
        // essa poggia "un solo PIREP aperto per (pilota, leg)".
        // open_key e' una colonna generata STORED: la calcola il server, e su di
        // essa poggia "un solo PIREP aperto per (pilota, leg)".
        builder.Ignore("OpenKey");
    }
}

internal sealed class PirepTransitionConfiguration : IEntityTypeConfiguration<PirepTransition>
{
    public void Configure(EntityTypeBuilder<PirepTransition> builder)
    {
        builder.ToTable("pirep_transition");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.PirepId).HasColumnName("pirep_id");
        builder.Property(x => x.FromStatus).HasColumnName("from_status").HasMaxLength(16);
        builder.Property(x => x.ToStatus).HasColumnName("to_status").HasMaxLength(16);
        builder.Property(x => x.ActorVid).HasColumnName("actor_vid");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.Channel).HasColumnName("channel").HasMaxLength(8);
        builder.Property(x => x.At).HasColumnName("at").HasColumnType("datetime(3)");
    }
}
