using AirportGateSystem.Application.Common;
using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AirportGateSystem.API.Controllers;

/// <summary>Registration, gate allocation and lifecycle management for arriving flights.</summary>
[ApiController]
[Route("api/flights")]
[Produces("application/json")]
public class FlightsController(IGateAssignmentService gateAssignmentService) : ControllerBase
{
    /// <summary>Registers an arriving flight and allocates a gate.</summary>
    /// <remarks>
    /// A gate qualifies when it is in service, free, serves the flight's terminal, and is
    /// rated for the aircraft. The smallest qualifying stand is selected so that wide-body
    /// capacity is preserved for the traffic that requires it.
    /// </remarks>
    /// <param name="dto">Arrival details of the flight to register.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <returns>The registered flight with its allocated gate.</returns>
    /// <response code="200">Gate allocated. The change is also broadcast over SignalR.</response>
    /// <response code="400">The payload failed validation, or no gate qualifies.</response>
    /// <response code="500">Unexpected server error.</response>
    [HttpPost]
    [ProducesResponseType(typeof(FlightResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<FlightResponseDto>> AssignGate(
        [FromBody] FlightCreateDto dto,
        CancellationToken cancellationToken)
    {
        // No try-catch by design: GlobalExceptionHandler owns the exception-to-status
        // mapping for the whole API, so that policy lives in one place instead of being
        // re-implemented, and drifting, in every action.
        var flight = await gateAssignmentService.AssignGateAsync(dto, cancellationToken);
        return Ok(flight);
    }

    /// <summary>Returns a filtered, paged slice of the arrivals list.</summary>
    /// <remarks>
    /// Paged rather than returning everything: the flight table grows without bound while
    /// the apron does not, so an unbounded list would degrade continuously in production.
    /// The envelope carries the total count so a client can render pagination without a
    /// second request. Page size is capped server-side.
    /// </remarks>
    /// <param name="parameters">Paging window and optional status / terminal filters.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Page returned.</response>
    /// <response code="400">Paging window or filter value is invalid.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<FlightResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<FlightResponseDto>>> GetFlights(
        [FromQuery] FlightQueryParameters parameters,
        CancellationToken cancellationToken)
    {
        var flights = await gateAssignmentService.GetFlightsAsync(parameters, cancellationToken);
        return Ok(flights);
    }

    /// <summary>Returns a single flight by its identifier.</summary>
    /// <param name="id">Identifier of the flight.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Flight found.</response>
    /// <response code="404">No flight with that identifier.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FlightResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FlightResponseDto>> GetFlightById(
        int id,
        CancellationToken cancellationToken)
    {
        var flight = await gateAssignmentService.GetFlightByIdAsync(id, cancellationToken);
        return Ok(flight);
    }

    /// <summary>Completes the flight and returns its stand to the allocation pool.</summary>
    /// <remarks>
    /// PATCH rather than PUT: this transitions one attribute of an existing resource and
    /// carries no body, so it is not a replacement. The operation is not idempotent by
    /// design — releasing an already-closed flight answers 409 instead of succeeding
    /// quietly, because a silent success would let a caller believe it freed a stand that
    /// another controller had since filled.
    /// </remarks>
    /// <param name="id">Identifier of the flight to release.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Flight completed and stand released.</response>
    /// <response code="404">No flight with that identifier.</response>
    /// <response code="409">The flight is already completed or cancelled.</response>
    [HttpPatch("{id:int}/release")]
    [ProducesResponseType(typeof(FlightResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FlightResponseDto>> ReleaseFlight(
        int id,
        CancellationToken cancellationToken)
    {
        var flight = await gateAssignmentService.ReleaseFlightAsync(id, cancellationToken);
        return Ok(flight);
    }

    /// <summary>Cancels the flight and returns its stand to the allocation pool.</summary>
    /// <remarks>
    /// A soft delete: the record is retained with status Cancelled. A cancelled arrival is
    /// operational history that stand-utilisation reporting and incident review both need,
    /// so the row is never removed. The response returns the cancelled flight rather than
    /// 204 so the caller can confirm which stand was freed.
    /// </remarks>
    /// <param name="id">Identifier of the flight to cancel.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Flight cancelled and stand released.</response>
    /// <response code="404">No flight with that identifier.</response>
    /// <response code="409">The flight is already completed or cancelled.</response>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(FlightResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FlightResponseDto>> CancelFlight(
        int id,
        CancellationToken cancellationToken)
    {
        var flight = await gateAssignmentService.CancelFlightAsync(id, cancellationToken);
        return Ok(flight);
    }
}
