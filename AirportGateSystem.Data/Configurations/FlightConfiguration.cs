using AirportGateSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AirportGateSystem.Data.Configurations;

public class FlightConfiguration : IEntityTypeConfiguration<Flight>
{
    public void Configure(EntityTypeBuilder<Flight> builder)
    {
        builder.HasKey(flight => flight.Id);

        builder.Property(flight => flight.FlightNumber)
            .IsRequired()
            .HasMaxLength(10);

        builder.HasIndex(flight => flight.FlightNumber);

        builder.Property(flight => flight.AircraftSize).IsRequired();
        builder.Property(flight => flight.FlightType).IsRequired();
        builder.Property(flight => flight.ArrivalTime).IsRequired();
        builder.Property(flight => flight.Status).IsRequired();

        // Covers both hot paths: the board filters on Status, and the release job
        // additionally ranges over ArrivalTime. Column order matters — equality first.
        builder.HasIndex(flight => new { flight.Status, flight.ArrivalTime });

        builder.Ignore(flight => flight.HoldsGate);

        // SetNull, not Cascade: taking a stand out of service is an operational event and
        // must never destroy the flight records that used it. They fall back to unassigned
        // and can be re-planned.
        builder.HasOne(flight => flight.AssignedGate)
            .WithMany(gate => gate.Flights)
            .HasForeignKey(flight => flight.AssignedGateId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
