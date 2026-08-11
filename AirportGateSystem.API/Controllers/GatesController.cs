using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace AirportGateSystem.API.Controllers;

/// <summary>Stand inventory and maintenance state.</summary>
[ApiController]
[Route("api/gates")]
[Produces("application/json")]
public class GatesController(IGateService gateService) : ControllerBase
{
    /// <summary>Returns every stand with its current availability and maintenance state.</summary>
    /// <remarks>
    /// Unpaged, unlike the flights list: the apron is a fixed, small inventory that does
    /// not grow with traffic, so paging would add ceremony without bounding anything.
    /// </remarks>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Stand list returned.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<GateDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<GateDto>>> GetGates(CancellationToken cancellationToken)
    {
        var gates = await gateService.GetAllGatesAsync(cancellationToken);
        return Ok(gates);
    }

    /// <summary>Takes a stand out of service, or returns it to service.</summary>
    /// <remarks>
    /// Maintenance is tracked separately from occupancy. Taking a stand out of service
    /// does not evict an aircraft already parked on it, and the aircraft later leaving
    /// does not end the maintenance — the allocator simply refuses to hand the stand out
    /// while either flag blocks it.
    ///
    /// Addressed by stand designator rather than database id, because that is the
    /// identifier printed on the apron and used over the radio.
    /// </remarks>
    /// <param name="gateNumber">Stand designator, for example A1.</param>
    /// <param name="dto">Target maintenance state, with a reason when taking it out.</param>
    /// <param name="cancellationToken">Propagates a client disconnection.</param>
    /// <response code="200">Maintenance state updated and broadcast over SignalR.</response>
    /// <response code="400">A reason is missing when taking the stand out of service.</response>
    /// <response code="404">No stand with that designator.</response>
    [HttpPatch("{gateNumber}/maintenance")]
    [ProducesResponseType(typeof(GateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GateDto>> SetMaintenance(
        string gateNumber,
        [FromBody] GateMaintenanceDto dto,
        CancellationToken cancellationToken)
    {
        var gate = await gateService.SetMaintenanceStateAsync(gateNumber, dto, cancellationToken);
        return Ok(gate);
    }
}
