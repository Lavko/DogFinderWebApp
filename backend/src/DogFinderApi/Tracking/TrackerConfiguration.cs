using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Tracking;

internal sealed class TrackerConfiguration : IEntityTypeConfiguration<Tracker>
{
    internal static void ConfigureIdentifier(PropertyBuilder<string> property)
    {
        property.HasMaxLength(100).UseCollation("Latin1_General_100_BIN2");
        // Match SQL binary collation when EF tracks keys that differ only by case.
        var comparer = new ValueComparer<string>(favorStructuralComparisons: false);
        property.Metadata.SetValueComparer(comparer);
        property.Metadata.SetProviderValueComparer(comparer);
    }

    public void Configure(EntityTypeBuilder<Tracker> builder)
    {
        builder.ToTable("Trackers", table =>
        {
            table.HasCheckConstraint("CK_Trackers_Id",
                "LEN([Id]) > 0 AND REPLACE([Id], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'");
            table.HasCheckConstraint("CK_Trackers_OwnerId", "LEN([OwnerId]) > 0");
        });
        builder.HasKey(t => t.Id);
        ConfigureIdentifier(builder.Property(t => t.Id));
        ConfigureIdentifier(builder.Property(t => t.OwnerId));
    }
}
