using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Tracking;

internal sealed class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.ToTable("Positions", table =>
        {
            table.HasCheckConstraint("CK_Positions_TrackerId",
                TrackerConfiguration.TrackerIdCheck(nameof(Position.TrackerId)));
            table.HasCheckConstraint("CK_Positions_Latitude", "[Latitude] BETWEEN -90 AND 90");
            table.HasCheckConstraint("CK_Positions_Longitude", "[Longitude] BETWEEN -180 AND 180");
            table.HasCheckConstraint("CK_Positions_Speed", "[Speed] >= 0");
            table.HasCheckConstraint("CK_Positions_RecordedAtUtc", "DATEPART(TZOFFSET, [RecordedAt]) = 0");
            table.HasCheckConstraint("CK_Positions_CreatedAtUtc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).UseIdentityColumn();
        TrackerConfiguration.ConfigureIdentifier(builder.Property(p => p.TrackerId));
        builder.HasOne<Tracker>().WithMany().HasForeignKey(p => p.TrackerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(p => p.RecordedAt).HasPrecision(7);
        builder.HasIndex(p => new { p.TrackerId, p.RecordedAt }).IsUnique();

        var createdAt = builder.Property(p => p.CreatedAt)
            .HasPrecision(7)
            .HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
        createdAt.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
        createdAt.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
    }
}
