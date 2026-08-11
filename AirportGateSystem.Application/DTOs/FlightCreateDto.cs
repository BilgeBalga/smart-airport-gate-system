using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.DTOs;

/// <summary>Arrival details submitted for gate allocation.</summary>
public record FlightCreateDto
{
    /// <summary>IATA flight designator. 3 to 10 characters.</summary>
    /// <example>TK2416</example>
    public string FlightNumber { get; init; } = string.Empty;

    /// <summary>Aircraft category. Determines the minimum stand rating required.</summary>
    /// <example>NarrowBody</example>
    public AircraftSize AircraftSize { get; init; }

    /// <summary>Terminal the flight is handled in. Must match the gate exactly.</summary>
    /// <example>Domestic</example>
    public FlightType FlightType { get; init; }

    /// <summary>Scheduled time of arrival, in UTC.</summary>
    /// <example>2026-08-12T09:30:00Z</example>
    public DateTime ArrivalTime { get; init; }
}
