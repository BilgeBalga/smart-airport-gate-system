using Microsoft.AspNetCore.SignalR;

namespace AirportGateSystem.API.Hubs;

/// <summary>
/// Push channel for the operations dashboard. Replaces the polling the board used to do:
/// a gate change is interesting the moment it happens, and a three-second poll was both
/// slower than that and busiest exactly when nothing was changing.
/// </summary>
/// <remarks>
/// Deliberately broadcast-only — no server-callable methods. Every state change goes
/// through the REST endpoints, which is where validation, authorisation and the exception
/// contract live. Letting clients mutate state over the hub would mean maintaining that
/// contract twice.
/// </remarks>
public sealed class GateOperationsHub : Hub
{
    /// <summary>Route the client connects to.</summary>
    public const string Route = "/hubs/gate-operations";

    /// <summary>Client handler invoked when a flight is created, released or cancelled.</summary>
    public const string FlightUpdateEvent = "ReceiveFlightUpdate";

    /// <summary>Client handler invoked when a stand changes availability or maintenance state.</summary>
    public const string GateUpdateEvent = "ReceiveGateUpdate";
}
