using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.Exceptions;

/// <summary>
/// Raised when no free stand matches the aircraft's size and terminal. A full apron is an
/// expected operational outcome rather than a fault, which is why it maps to 400 and is
/// logged at Warning — a 500 here would page an on-call engineer for normal traffic.
/// </summary>
public sealed class NoAvailableGateException(
    string flightNumber,
    AircraftSize aircraftSize,
    FlightType flightType)
    : Exception($"No available gate for flight '{flightNumber}' ({flightType}, {aircraftSize}).");
