using DogFinderApi.Tracking;
using DogFinderApi.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Data;

public sealed class DogFinderDbContext(DbContextOptions<DogFinderDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<ApplicationSession> Sessions => Set<ApplicationSession>();
    public DbSet<Tracker> Trackers => Set<Tracker>();
    public DbSet<TrackerAssignment> TrackerAssignments => Set<TrackerAssignment>();
    public DbSet<Position> Positions => Set<Position>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new AccountConfiguration());
        modelBuilder.ApplyConfiguration(new SessionConfiguration());
        modelBuilder.Entity<IdentityUserLogin<Guid>>().Property(login => login.LoginProvider).HasMaxLength(32);
        modelBuilder.Entity<IdentityUserLogin<Guid>>().Property(login => login.ProviderKey)
            .HasMaxLength(256).UseCollation("Latin1_General_100_BIN2");
        modelBuilder.Entity<IdentityUserToken<Guid>>().Property(token => token.LoginProvider).HasMaxLength(32);
        modelBuilder.Entity<IdentityUserToken<Guid>>().Property(token => token.Name).HasMaxLength(128);
        modelBuilder.Entity<IdentityRole<Guid>>().HasData(new IdentityRole<Guid>
        {
            Id = Guid.Parse("a801b719-084e-4d4b-b341-35e3367b0711"), Name = "User", NormalizedName = "USER",
            ConcurrencyStamp = "efcfd9be-9f35-4ba7-90b0-f5f5859e858f"
        });
        modelBuilder.ApplyConfiguration(new TrackerConfiguration());
        modelBuilder.ApplyConfiguration(new TrackerAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new PositionConfiguration());
    }
}
