using AirportGateSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace AirportGateSystem.Data.Context;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Gate> Gates => Set<Gate>();

    public DbSet<Flight> Flights => Set<Flight>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Mapping lives in IEntityTypeConfiguration classes rather than here, so this
        // method does not grow into the usual thousand-line god method as entities are added.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
