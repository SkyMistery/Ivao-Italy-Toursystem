using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TourSystem.Domain.Entities;

namespace TourSystem.Infrastructure.Persistence.Configurations;

internal sealed class AirportConfiguration : IEntityTypeConfiguration<Airport>
{
    public void Configure(EntityTypeBuilder<Airport> builder)
    {
        builder.ToTable("airport_cache");
        builder.HasKey(x => x.Icao);

        builder.Property(x => x.Icao).HasColumnName("icao").HasColumnType("char(4)").ValueGeneratedNever();
        builder.Property(x => x.Iata).HasColumnName("iata").HasColumnType("char(3)");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(160);
        builder.Property(x => x.Country).HasColumnName("country").HasColumnType("char(2)");
        builder.Property(x => x.Lat).HasColumnName("lat");
        builder.Property(x => x.Lon).HasColumnName("lon");
        builder.Property(x => x.ElevationFt).HasColumnName("elevation_ft");
        builder.Property(x => x.MagneticVariation).HasColumnName("magnetic_var").HasPrecision(5, 1);
        builder.Property(x => x.TransitionAltitude).HasColumnName("transition_altitude");
        builder.Property(x => x.CenterId).HasColumnName("center_id").HasColumnType("char(4)");
        builder.Property(x => x.IsMilitary).HasColumnName("is_military");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.Property(x => x.Source).HasColumnName("source").HasMaxLength(12);
        builder.Property(x => x.SyncedAt).HasColumnName("synced_at").HasColumnType("datetime(3)");
    }
}

internal sealed class RunwayConfiguration : IEntityTypeConfiguration<Runway>
{
    public void Configure(EntityTypeBuilder<Runway> builder)
    {
        builder.ToTable("runway_cache");
        builder.HasKey(x => new { x.Icao, x.Ident });

        builder.Property(x => x.Icao).HasColumnName("icao").HasColumnType("char(4)");
        builder.Property(x => x.Ident).HasColumnName("ident").HasMaxLength(6);
        builder.Property(x => x.LatThreshold).HasColumnName("lat_thr");
        builder.Property(x => x.LonThreshold).HasColumnName("lon_thr");
        builder.Property(x => x.BearingMagneticDeg).HasColumnName("bearing_mag_deg").HasPrecision(5, 1);
        builder.Property(x => x.LengthFt).HasColumnName("length_ft");
        builder.Property(x => x.WidthFt).HasColumnName("width_ft");
        builder.Property(x => x.ElevationFt).HasColumnName("elevation_ft");
        builder.Property(x => x.Source).HasColumnName("source").HasMaxLength(12);
        builder.Property(x => x.SyncedAt).HasColumnName("synced_at").HasColumnType("datetime(3)");
    }
}
