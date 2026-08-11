using AirportGateSystem.Core.Entities;
using AirportGateSystem.Core.Enums;
using AirportGateSystem.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace AirportGateSystem.Data.Seed;

/// <summary>
/// Puts a handful of arrivals on the board at startup, so the first person to open the
/// dashboard sees a working apron rather than an empty table.
/// </summary>
/// <remarks>
/// Gates are seeded through <c>HasData</c>, but flights cannot be: <c>HasData</c> takes
/// compile-time constants only, and a flight pinned to a fixed past timestamp would be
/// recycled by the release job on its very first pass. These are therefore stamped
/// relative to startup, which also keeps them inside the release window so they take part
/// in the normal turnaround cycle instead of sitting on the board forever.
/// </remarks>
internal static class FlightSeeder
{
    private static readonly (string FlightNumber, AircraftSize Size, FlightType Type, string GateNumber, int SecondsAgo)[] InitialArrivals =
    [
        ("TK1903", AircraftSize.NarrowBody, FlightType.Domestic, "B1", 20),
        ("LH1323", AircraftSize.WideBody, FlightType.International, "A1", 35),
        ("XQ456", AircraftSize.NarrowBody, FlightType.International, "A3", 50)
    ];

    public static async Task SeedAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        if (await context.Flights.AnyAsync(cancellationToken))
        {
            return;
        }

        var gatesByNumber = await context.Gates.ToDictionaryAsync(
            gate => gate.GateNumber,
            cancellationToken);

        var now = DateTime.UtcNow;

        foreach (var arrival in InitialArrivals)
        {
            if (!gatesByNumber.TryGetValue(arrival.GateNumber, out var gate))
            {
                continue;
            }

            context.Flights.Add(new Flight
            {
                FlightNumber = arrival.FlightNumber,
                AircraftSize = arrival.Size,
                FlightType = arrival.Type,
                ArrivalTime = now.AddSeconds(-arrival.SecondsAgo),
                AssignedGateId = gate.Id
            });

            // The stand is occupied for as long as the aircraft is on it; leaving the
            // gate available here would let the system hand it out twice.
            gate.IsAvailable = false;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
