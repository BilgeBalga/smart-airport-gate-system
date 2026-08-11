using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.DTOs;

/// <summary>A flight and its allocated gate, as shown on the arrivals board.</summary>
/// <param name="Id">Unique identifier of the flight record.</param>
/// <param name="FlightNumber">IATA flight designator.</param>
/// <param name="AircraftSize">Aircraft category.</param>
/// <param name="FlightType">Terminal the flight is handled in.</param>
/// <param name="ArrivalTime">Scheduled time of arrival, in UTC.</param>
/// <param name="GateNumber">Allocated stand, or null while the flight is awaiting one.</param>
/// <param name="Status">Lifecycle state. Only a scheduled flight still holds its stand.</param>
/// <param name="ReleasedAt">When the stand was handed back, in UTC. Null until then.</param>
public record FlightResponseDto(
    int Id,
    string FlightNumber,
    AircraftSize AircraftSize,
    FlightType FlightType,
    DateTime ArrivalTime,
    string? GateNumber,
    FlightStatus Status,
    DateTime? ReleasedAt);
