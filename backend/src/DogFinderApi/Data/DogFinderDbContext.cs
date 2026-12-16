using DogFinderApi.Tracking;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Data;

public sealed class DogFinderDbContext(DbContextOptions<DogFinderDbContext> options)
    : DbContext(options)
{
    public DbSet<Tracker> Trackers => Set<Tracker>();
    public DbSet<Position> Positions => Set<Position>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TrackerConfiguration());
        modelBuilder.ApplyConfiguration(new PositionConfiguration());
    }
}
