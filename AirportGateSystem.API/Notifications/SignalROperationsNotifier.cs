using AirportGateSystem.API.Hubs;
using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace AirportGateSystem.API.Notifications;

/// <summary>
/// SignalR implementation of the Application layer's broadcast port. This is the only
/// class in the solution that knows a WebSocket exists — the use cases depend on
/// <see cref="IOperationsNotifier"/> and would run unchanged behind a message bus.
/// </summary>
internal sealed class SignalROperationsNotifier(IHubContext<GateOperationsHub> hubContext)
    : IOperationsNotifier
{
    public Task FlightUpdatedAsync(FlightResponseDto flight, CancellationToken cancellationToken = default) =>
        hubContext.Clients.All.SendAsync(GateOperationsHub.FlightUpdateEvent, flight, cancellationToken);

    public Task GateUpdatedAsync(GateDto gate, CancellationToken cancellationToken = default) =>
        hubContext.Clients.All.SendAsync(GateOperationsHub.GateUpdateEvent, gate, cancellationToken);
}
