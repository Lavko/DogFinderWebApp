using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Authentication;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<ApplicationSession>
{
    public void Configure(EntityTypeBuilder<ApplicationSession> builder)
    {
        builder.ToTable("ApplicationSessions");
        builder.HasKey(session => session.Id);
        builder.Property(session => session.ExpiresAt).HasPrecision(7);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(session => session.UserId);
    }
}
