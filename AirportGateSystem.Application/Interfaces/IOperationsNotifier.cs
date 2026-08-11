using AirportGateSystem.Application.DTOs;

namespace AirportGateSystem.Application.Interfaces;

/// <summary>
/// Outbound channel for operational changes that connected dashboards need to see at once.
/// </summary>
/// <remarks>
/// Declared here and implemented in the API layer so the use cases stay unaware of SignalR.
/// Broadcasting is a delivery concern: swapping it for a message bus, or dropping it in a
/// worker that has no clients, must not require editing a single business rule.
/// Implementations are expected to be best-effort — a failed broadcast must never roll back
/// a committed assignment.
/// </remarks>
public interface IOperationsNotifier
{
    Task FlightUpdatedAsync(FlightResponseDto flight, CancellationToken cancellationToken = default);

    Task GateUpdatedAsync(GateDto gate, CancellationToken cancellationToken = default);
}
