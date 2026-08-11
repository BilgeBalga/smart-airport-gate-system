using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Core.Entities;

namespace AirportGateSystem.Application.Mapping;

internal static class FlightMappingExtensions
{
    /// <summary>
    /// The gate number is an explicit parameter rather than a read of
    /// <c>flight.AssignedGate?.GateNumber</c>. Reading the navigation property would make
    /// "no gate assigned" and "gate not loaded" indistinguishable — both render as null,
    /// and the second is a bug that would reach the board silently.
    /// </summary>
    internal static FlightResponseDto ToResponseDto(this Flight flight, string? gateNumber) =>
        new(
            flight.Id,
            flight.FlightNumber,
            flight.AircraftSize,
            flight.FlightType,
            flight.ArrivalTime,
            gateNumber,
            flight.Status,
            flight.ReleasedAt);

    internal static GateDto ToDto(this Gate gate) =>
        new(
            gate.GateNumber,
            gate.SupportedSize,
            gate.SupportedType,
            gate.IsAvailable,
            gate.IsOperational,
            gate.IsAvailable && gate.IsOperational);
}
