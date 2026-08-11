using AirportGateSystem.Core.Common;
using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Core.Entities;

public class Flight : BaseEntity
{
    public required string FlightNumber { get; set; }

    public required AircraftSize AircraftSize { get; set; }

    public required FlightType FlightType { get; set; }

    public required DateTime ArrivalTime { get; set; }

    /// <summary>Null until the assignment engine places the flight on a stand.</summary>
    public int? AssignedGateId { get; set; }

    public Gate? AssignedGate { get; set; }

    public FlightStatus Status { get; set; } = FlightStatus.Scheduled;

    /// <summary>
    /// When the stand was handed back. Kept separate from <see cref="Status"/> because
    /// "which flights released late" is an operational question the status alone cannot answer.
    /// </summary>
    public DateTime? ReleasedAt { get; set; }

    /// <summary>
    /// Only a scheduled flight holds its stand. Releasing or cancelling anything else is a
    /// conflicting request, not a no-op — silently succeeding would hide a caller's bug.
    /// </summary>
    public bool HoldsGate => Status == FlightStatus.Scheduled && AssignedGateId.HasValue;
}
