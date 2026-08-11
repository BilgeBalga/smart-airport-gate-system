namespace AirportGateSystem.Application.DTOs;

/// <summary>Requested maintenance state for a stand.</summary>
/// <param name="IsOperational">True returns the stand to service, false takes it out.</param>
/// <param name="Reason">
/// Optional free-text note. Carried on the request rather than inferred, because
/// "why was A2 out for six hours" is the first question asked after the fact.
/// </param>
public record GateMaintenanceDto(bool IsOperational, string? Reason = null);
