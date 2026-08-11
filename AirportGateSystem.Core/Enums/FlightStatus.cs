namespace AirportGateSystem.Core.Enums;

/// <summary>
/// Lifecycle of an arrival. Modelled as a status rather than a pair of booleans so the
/// states stay mutually exclusive by construction — a flight cannot be both completed
/// and cancelled, and no combination of flags has to be validated at every read site.
/// </summary>
public enum FlightStatus
{
    /// <summary>On stand, or awaiting one. The only state that holds a gate.</summary>
    Scheduled = 1,

    /// <summary>Turnaround finished and the stand handed back.</summary>
    Completed = 2,

    /// <summary>Withdrawn before departure. The stand is released, the record is kept.</summary>
    Cancelled = 3
}
