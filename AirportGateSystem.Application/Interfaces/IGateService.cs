using AirportGateSystem.Application.DTOs;

namespace AirportGateSystem.Application.Interfaces;

/// <summary>
/// Stand inventory and maintenance. Kept apart from <see cref="IGateAssignmentService"/>
/// because the audiences differ: allocation is driven by arriving traffic, maintenance by
/// engineering, and a caller allowed to take a stand out of service is not necessarily
/// allowed to assign flights.
/// </summary>
public interface IGateService
{
    Task<IReadOnlyList<GateDto>> GetAllGatesAsync(CancellationToken cancellationToken = default);

    /// <summary>Takes a stand out of service or returns it.</summary>
    /// <exception cref="Exceptions.ResourceNotFoundException">No stand with that designator.</exception>
    Task<GateDto> SetMaintenanceStateAsync(
        string gateNumber,
        GateMaintenanceDto dto,
        CancellationToken cancellationToken = default);
}
