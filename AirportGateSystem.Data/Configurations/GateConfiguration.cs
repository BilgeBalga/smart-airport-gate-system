using AirportGateSystem.Core.Entities;
using AirportGateSystem.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportGateSystem.Data.Configurations;

public class GateConfiguration : IEntityTypeConfiguration<Gate>
{
    public void Configure(EntityTypeBuilder<Gate> builder)
    {
        builder.HasKey(gate => gate.Id);

        builder.Property(gate => gate.GateNumber)
            .IsRequired()
            .HasMaxLength(10);

        builder.HasIndex(gate => gate.GateNumber)
            .IsUnique();

        builder.Property(gate => gate.SupportedSize).IsRequired();
        builder.Property(gate => gate.SupportedType).IsRequired();
        builder.Property(gate => gate.IsAvailable).IsRequired();
        builder.Property(gate => gate.IsOperational).IsRequired();

        builder.HasData(SeedGates());
    }

    /// <summary>
    /// Terminal 2 (A stands) handles international traffic, Terminal 1 (B/C stands)
    /// domestic. C1 ships under maintenance to exercise the "no suitable gate" path.
    /// </summary>
    private static IEnumerable<Gate> SeedGates() =>
    [
        new()
        {
            Id = 1,
            GateNumber = "A1",
            SupportedSize = AircraftSize.WideBody,
            SupportedType = FlightType.International,
            IsAvailable = true
        },
        new()
        {
            Id = 2,
            GateNumber = "A2",
            SupportedSize = AircraftSize.WideBody,
            SupportedType = FlightType.International,
            IsAvailable = true
        },
        new()
        {
            Id = 3,
            GateNumber = "A3",
            SupportedSize = AircraftSize.NarrowBody,
            SupportedType = FlightType.International,
            IsAvailable = true
        },
        new()
        {
            Id = 4,
            GateNumber = "B1",
            SupportedSize = AircraftSize.NarrowBody,
            SupportedType = FlightType.Domestic,
            IsAvailable = true
        },
        new()
        {
            Id = 5,
            GateNumber = "B2",
            SupportedSize = AircraftSize.NarrowBody,
            SupportedType = FlightType.Domestic,
            IsAvailable = true
        },
        new()
        {
            Id = 6,
            GateNumber = "C1",
            SupportedSize = AircraftSize.WideBody,
            SupportedType = FlightType.Domestic,
            IsAvailable = true,
            // Free but out of service, which is the point: it proves the allocator honours
            // maintenance rather than merely checking occupancy.
            IsOperational = false
        }
    ];
}
