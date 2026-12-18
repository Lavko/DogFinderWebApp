using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DogFinderApi.Authentication;

public sealed class ApplicationUser : IdentityUser<Guid>;

public sealed class ApplicationSession
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}

internal sealed class AccountConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(user => user.Email).IsRequired();
        builder.Property(user => user.NormalizedEmail).IsRequired();
        builder.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
    }
}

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
