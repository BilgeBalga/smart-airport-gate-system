using AirportGateSystem.Core.Interfaces;
using AirportGateSystem.Data.Context;
using AirportGateSystem.Data.Repositories;
using AirportGateSystem.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AirportGateSystem.Data;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the persistence layer. Consumers only ever see the Core abstractions,
    /// which is why swapping the provider is a flag here and not a change anywhere else.
    /// </summary>
    public static IServiceCollection AddDataLayer(
        this IServiceCollection services,
        bool useInMemory = true,
        string connectionString = "Data Source=airportgate.db")
    {
        services.AddDbContext<AppDbContext>(options =>
        {
            if (useInMemory)
            {
                options.UseInMemoryDatabase("AirportGateDb");
            }
            else
            {
                options.UseSqlite(connectionString);
            }
        });

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    /// <summary>
    /// Brings the store up and puts the seeded apron and arrivals in place.
    /// </summary>
    /// <remarks>
    /// EnsureCreated is chosen over migrations for the MVP: with the in-memory provider
    /// there is no schema to version, and it keeps the repository free of migration files
    /// that would be regenerated anyway once the real database is chosen.
    /// </remarks>
    // TODO: For production, replace EnsureCreatedAsync with MigrateAsync and run it from a
    // deployment step rather than app start — several instances racing to create a schema
    // on boot is how you get a half-migrated database.
    public static async Task InitializeDatabaseAsync(this IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await context.Database.EnsureCreatedAsync();
        await FlightSeeder.SeedAsync(context);
    }
}
