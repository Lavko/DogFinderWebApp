using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Tracking;

internal sealed class TrackerConfiguration : IEntityTypeConfiguration<Tracker>
{
    // SQL Server pads strings for equality checks, including foreign keys.
    internal static string TrackerIdCheck(string column) =>
        $"LEN([{column}]) > 0 AND DATALENGTH([{column}]) = DATALENGTH(RTRIM([{column}])) " +
        $"AND REPLACE([{column}], N'-', N'_') NOT LIKE N'%[^A-Za-z0-9_]%'";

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
            table.HasCheckConstraint("CK_Trackers_Id", TrackerIdCheck(nameof(Tracker.Id)));
            table.HasCheckConstraint("CK_Trackers_LocalDeviceOwnerId", "LEN([LocalDeviceOwnerId]) > 0");
        });
        builder.HasKey(t => t.Id);
        ConfigureIdentifier(builder.Property(t => t.Id));
        builder.Property(t => t.LocalDeviceOwnerId).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2");
    }
}
