using AirportGateSystem.Core.Common;
using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Core.Entities;

public class Gate : BaseEntity
{
    public required string GateNumber { get; set; }

    /// <summary>Largest aircraft category the stand can physically handle.</summary>
    public required AircraftSize SupportedSize { get; set; }

    /// <summary>Terminal the gate belongs to: domestic or international passenger flow.</summary>
    public required FlightType SupportedType { get; set; }

    /// <summary>
    /// Whether the stand is free right now. Distinct from <see cref="IsOperational"/>:
    /// this one changes many times a day as aircraft come and go.
    /// </summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>
    /// Whether the stand is in service at all. Maintenance is an engineering decision that
    /// outlives any single flight, so it is tracked separately — clearing an aircraft off a
    /// stand must never quietly return a gate that is under maintenance to the pool.
    /// </summary>
    public bool IsOperational { get; set; } = true;

    public ICollection<Flight> Flights { get; } = [];

    /// <summary>
    /// Eligibility rule for this stand. It lives on the entity rather than in the
    /// assignment service because it is a physical property of the gate: a wide-body
    /// will not fit a narrow-body stand, and there is no passenger route between the
    /// domestic and international piers. Any future caller gets the rule for free.
    /// </summary>
    public bool CanAccommodate(Flight flight) =>
        IsOperational &&
        IsAvailable &&
        SupportedType == flight.FlightType &&
        SupportedSize >= flight.AircraftSize;
}
