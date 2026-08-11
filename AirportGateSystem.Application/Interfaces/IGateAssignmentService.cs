using AirportGateSystem.Application.Common;
using AirportGateSystem.Application.DTOs;

namespace AirportGateSystem.Application.Interfaces;

/// <summary>
/// The gate allocation lifecycle: placing an arrival on a stand and handing that stand
/// back, whether the flight completed, was cancelled, or simply timed out.
/// </summary>
public interface IGateAssignmentService
{
    /// <exception cref="Exceptions.NoAvailableGateException">No stand qualifies.</exception>
    Task<FlightResponseDto> AssignGateAsync(
        FlightCreateDto dto,
        CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.ResourceNotFoundException">No flight with that id.</exception>
    Task<FlightResponseDto> GetFlightByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    /// <summary>Filtered, paged slice of the arrivals list.</summary>
    Task<PagedResult<FlightResponseDto>> GetFlightsAsync(
        FlightQueryParameters parameters,
        CancellationToken cancellationToken = default);

    /// <summary>Completes the flight and returns its stand to the pool.</summary>
    /// <exception cref="Exceptions.ResourceNotFoundException">No flight with that id.</exception>
    /// <exception cref="Exceptions.FlightStateConflictException">The flight no longer holds a stand.</exception>
    Task<FlightResponseDto> ReleaseFlightAsync(
        int id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels the flight and returns its stand. The record is kept rather than deleted:
    /// a cancelled arrival is operational history, and a hard delete would take the audit
    /// trail with it.
    /// </summary>
    /// <exception cref="Exceptions.ResourceNotFoundException">No flight with that id.</exception>
    /// <exception cref="Exceptions.FlightStateConflictException">The flight is already closed.</exception>
    Task<FlightResponseDto> CancelFlightAsync(
        int id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes every flight whose turnaround window has elapsed and hands its stand back,
    /// so the apron does not fill up permanently.
    /// </summary>
    /// <returns>How many flights were released.</returns>
    Task<int> ReleaseOldFlightsAsync(CancellationToken cancellationToken = default);
}
