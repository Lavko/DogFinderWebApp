using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Data;

public sealed class DogFinderDbContext(DbContextOptions<DogFinderDbContext> options)
    : DbContext(options);
