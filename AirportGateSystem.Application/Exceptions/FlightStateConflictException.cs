using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.Exceptions;

/// <summary>
/// The flight exists but is not in a state that allows the requested transition — for
/// example releasing a stand from a flight that was already completed.
/// </summary>
/// <remarks>
/// Mapped to 409 rather than being treated as success. Silently accepting a second release
/// would let a client believe it freed a stand that someone else had already taken.
/// </remarks>
public sealed class FlightStateConflictException(
    string flightNumber,
    FlightStatus currentStatus,
    string attemptedAction)
    : Exception($"Flight '{flightNumber}' is {currentStatus} and cannot be {attemptedAction}.");
