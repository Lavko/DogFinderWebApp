using DogFinderApi.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Tracking;

public sealed class TrackerAssignment
{
    public Guid UserId { get; init; }
    public required string TrackerId { get; init; }
}

internal sealed class TrackerAssignmentConfiguration : IEntityTypeConfiguration<TrackerAssignment>
{
    public void Configure(EntityTypeBuilder<TrackerAssignment> builder)
    {
        builder.ToTable("TrackerAssignments", table =>
            table.HasCheckConstraint("CK_TrackerAssignments_TrackerId", TrackerConfiguration.TrackerIdCheck(nameof(TrackerAssignment.TrackerId))));
        builder.HasKey(assignment => new { assignment.UserId, assignment.TrackerId });
        TrackerConfiguration.ConfigureIdentifier(builder.Property(assignment => assignment.TrackerId));
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(assignment => assignment.UserId);
        builder.HasOne<Tracker>().WithMany().HasForeignKey(assignment => assignment.TrackerId);
    }
}
