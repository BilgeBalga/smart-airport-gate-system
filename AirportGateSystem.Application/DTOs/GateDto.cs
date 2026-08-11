using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.DTOs;

/// <summary>Current operational state of a stand.</summary>
/// <param name="GateNumber">Stand designator, for example A1 or B2.</param>
/// <param name="SupportedSize">Largest aircraft category the stand can take.</param>
/// <param name="SupportedType">Terminal the stand serves.</param>
/// <param name="IsAvailable">False while an aircraft occupies the stand.</param>
/// <param name="IsOperational">False while the stand is under maintenance.</param>
/// <param name="CanAcceptTraffic">
/// Convenience flag combining both states. Exposed so a client does not re-implement the
/// rule and drift from the server's definition of an allocatable stand.
/// </param>
public record GateDto(
    string GateNumber,
    AircraftSize SupportedSize,
    FlightType SupportedType,
    bool IsAvailable,
    bool IsOperational,
    bool CanAcceptTraffic);
