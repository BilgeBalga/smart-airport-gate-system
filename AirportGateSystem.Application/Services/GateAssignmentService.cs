using AirportGateSystem.Application.Common;
using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Exceptions;
using AirportGateSystem.Application.Interfaces;
using AirportGateSystem.Application.Mapping;
using AirportGateSystem.Core.Entities;
using AirportGateSystem.Core.Enums;
using AirportGateSystem.Core.Interfaces;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace AirportGateSystem.Application.Services;

public class GateAssignmentService(
    IUnitOfWork unitOfWork,
    IValidator<FlightCreateDto> flightValidator,
    IValidator<FlightQueryParameters> queryValidator,
    IOperationsNotifier notifier,
    ILogger<GateAssignmentService> logger) : IGateAssignmentService
{
    /// <summary>
    /// How long an aircraft is assumed to hold its stand. A real turnaround is 30-90
    /// minutes; one minute is a demo value that keeps the apron cycling on screen.
    /// </summary>
    private static readonly TimeSpan TurnaroundWindow = TimeSpan.FromMinutes(1);

    public async Task<FlightResponseDto> AssignGateAsync(
        FlightCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        // Validating inside the use case rather than through an MVC filter: the rules are
        // properties of the domain, so they must hold for a background job or a future
        // gRPC caller too, not only for whoever comes in over HTTP today. The resulting
        // ValidationException is shaped into a 400 by GlobalExceptionHandler.
        await flightValidator.ValidateAndThrowAsync(dto, cancellationToken);

        var flight = new Flight
        {
            FlightNumber = dto.FlightNumber,
            AircraftSize = dto.AircraftSize,
            FlightType = dto.FlightType,
            ArrivalTime = dto.ArrivalTime
        };

        var gate = await FindSuitableGateAsync(flight, cancellationToken);

        if (gate is null)
        {
            logger.LogWarning(
                "No available gate for flight {FlightNumber} ({FlightType}, {AircraftSize})",
                dto.FlightNumber,
                dto.FlightType,
                dto.AircraftSize);

            throw new NoAvailableGateException(dto.FlightNumber, dto.AircraftSize, dto.FlightType);
        }

        flight.AssignedGateId = gate.Id;
        gate.IsAvailable = false;

        await unitOfWork.Flights.AddAsync(flight, cancellationToken);
        unitOfWork.Gates.Update(gate);

        // One commit for both aggregates. Two separate saves could fail between them and
        // leave a stand blocked by a flight that was never persisted — an operator would
        // have to free it by hand.
        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Assigned gate {GateNumber} to flight {FlightNumber}",
            gate.GateNumber,
            flight.FlightNumber);

        var response = flight.ToResponseDto(gate.GateNumber);

        // Broadcast after the commit, never before: a client must not be told about a
        // state the database has not accepted yet.
        await NotifyAsync(response, gate, cancellationToken);

        return response;
    }

    public async Task<FlightResponseDto> GetFlightByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var flight = await unitOfWork.Flights.GetByIdAsync(id, cancellationToken)
            ?? throw new ResourceNotFoundException("Flight", id);

        return flight.ToResponseDto(await ResolveGateNumberAsync(flight, cancellationToken));
    }

    public async Task<PagedResult<FlightResponseDto>> GetFlightsAsync(
        FlightQueryParameters parameters,
        CancellationToken cancellationToken = default)
    {
        await queryValidator.ValidateAndThrowAsync(parameters, cancellationToken);

        // Built once and handed to both the count and the page query, so the two can never
        // disagree about what the caller asked for.
        var filter = BuildFilter(parameters);

        var totalCount = await unitOfWork.Flights.CountAsync(filter, cancellationToken);

        var flights = await unitOfWork.Flights.FindPagedAsync(
            filter,
            flight => flight.ArrivalTime,
            (parameters.Page - 1) * parameters.PageSize,
            parameters.PageSize,
            cancellationToken);

        var gateNumbers = await LoadGateNumbersAsync(cancellationToken);

        var items = flights
            .Select(flight => flight.ToResponseDto(ResolveGateNumber(flight, gateNumbers)))
            .ToList();

        return new PagedResult<FlightResponseDto>(
            items,
            parameters.Page,
            parameters.PageSize,
            totalCount);
    }

    public async Task<FlightResponseDto> ReleaseFlightAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        await CloseFlightAsync(id, FlightStatus.Completed, "released", cancellationToken);

    public async Task<FlightResponseDto> CancelFlightAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        await CloseFlightAsync(id, FlightStatus.Cancelled, "cancelled", cancellationToken);

    public async Task<int> ReleaseOldFlightsAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - TurnaroundWindow;

        var expiredFlights = await unitOfWork.Flights.FindAsync(
            flight => flight.Status == FlightStatus.Scheduled
                      && flight.AssignedGateId != null
                      && flight.ArrivalTime < cutoff,
            cancellationToken);

        if (expiredFlights.Count == 0)
        {
            return 0;
        }

        var occupiedGateIds = expiredFlights
            .Select(flight => flight.AssignedGateId!.Value)
            .Distinct()
            .ToList();

        var gatesToRelease = await unitOfWork.Gates.FindAsync(
            gate => occupiedGateIds.Contains(gate.Id),
            cancellationToken);

        var releasedAt = DateTime.UtcNow;

        foreach (var gate in gatesToRelease)
        {
            // Only availability is restored. A stand taken out of service while occupied
            // stays out of service — the aircraft leaving does not end the maintenance.
            gate.IsAvailable = true;
            unitOfWork.Gates.Update(gate);
        }

        foreach (var flight in expiredFlights)
        {
            // AssignedGateId is kept rather than nulled: it is the historical record of
            // which stand this flight used. Only IsAvailable governs allocation.
            flight.Status = FlightStatus.Completed;
            flight.ReleasedAt = releasedAt;
            unitOfWork.Flights.Update(flight);
        }

        // Same atomicity argument as the assignment path, inverted: a freed gate without
        // its flight marked complete would be handed out while the aircraft is still on it.
        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Released {GateCount} gate(s) from {FlightCount} completed flight(s)",
            gatesToRelease.Count,
            expiredFlights.Count);

        var gateNumbers = gatesToRelease.ToDictionary(gate => gate.Id, gate => gate.GateNumber);

        foreach (var flight in expiredFlights)
        {
            await NotifyFlightAsync(
                flight.ToResponseDto(ResolveGateNumber(flight, gateNumbers)),
                cancellationToken);
        }

        foreach (var gate in gatesToRelease)
        {
            await NotifyGateAsync(gate, cancellationToken);
        }

        return expiredFlights.Count;
    }

    /// <summary>
    /// Release and cancel differ only in the status they land on, so the transition,
    /// the gate hand-back and the broadcast live in one place rather than being written
    /// twice and drifting apart.
    /// </summary>
    private async Task<FlightResponseDto> CloseFlightAsync(
        int id,
        FlightStatus targetStatus,
        string attemptedAction,
        CancellationToken cancellationToken)
    {
        var flight = await unitOfWork.Flights.GetByIdAsync(id, cancellationToken)
            ?? throw new ResourceNotFoundException("Flight", id);

        if (flight.Status != FlightStatus.Scheduled)
        {
            throw new FlightStateConflictException(flight.FlightNumber, flight.Status, attemptedAction);
        }

        Gate? gate = null;

        if (flight.AssignedGateId is { } gateId)
        {
            gate = await unitOfWork.Gates.GetByIdAsync(gateId, cancellationToken);

            if (gate is not null)
            {
                gate.IsAvailable = true;
                unitOfWork.Gates.Update(gate);
            }
        }

        flight.Status = targetStatus;
        flight.ReleasedAt = DateTime.UtcNow;
        unitOfWork.Flights.Update(flight);

        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Flight {FlightNumber} marked {Status}; gate {GateNumber} returned to the pool",
            flight.FlightNumber,
            targetStatus,
            gate?.GateNumber ?? "(none)");

        var response = flight.ToResponseDto(gate?.GateNumber);
        await NotifyAsync(response, gate, cancellationToken);

        return response;
    }

    /// <summary>
    /// Picks the smallest stand that still fits. A first-match implementation would park
    /// a narrow-body on a wide-body pier and leave the next long-haul arrival with
    /// nowhere to go; wide-body stands are the scarce resource and are protected here.
    /// </summary>
    // TODO: Add optimistic concurrency (a RowVersion on Gate) before this runs anywhere
    // but a single instance. Two callers can read the same gate as available and both be
    // assigned it — the read and the write are not one atomic operation today.
    private async Task<Gate?> FindSuitableGateAsync(Flight flight, CancellationToken cancellationToken)
    {
        // Both flags are filtered in the database: a stand under maintenance must never
        // reach the eligibility check, however free it looks.
        var candidateGates = await unitOfWork.Gates.FindAsync(
            gate => gate.IsAvailable && gate.IsOperational,
            cancellationToken);

        // Size and terminal are evaluated in memory because CanAccommodate is domain
        // behaviour on the entity and cannot be translated to SQL. The database has
        // already narrowed the set, so what is materialised stays small.
        return candidateGates
            .Where(gate => gate.CanAccommodate(flight))
            .OrderBy(gate => gate.SupportedSize)
            .ThenBy(gate => gate.GateNumber)
            .FirstOrDefault();
    }

    private static System.Linq.Expressions.Expression<Func<Flight, bool>> BuildFilter(
        FlightQueryParameters parameters) =>
        flight =>
            (parameters.Status == null || flight.Status == parameters.Status)
            && (parameters.FlightType == null || flight.FlightType == parameters.FlightType);

    private async Task<IReadOnlyDictionary<int, string>> LoadGateNumbersAsync(
        CancellationToken cancellationToken)
    {
        // Intentionally not using .Include(f => f.AssignedGate): Include is an EF Core
        // extension method, and calling it here would put an ORM dependency in the
        // Application layer that every later use case would inherit. The gate table is a
        // small, slow-moving lookup, so one extra query and an in-memory join is the
        // cheaper trade. If it ever stops being cheap, the fix is an include-capable
        // method on IGenericRepository — the abstraction absorbs it, this one does not.
        var gates = await unitOfWork.Gates.GetAllAsync(cancellationToken);

        return gates.ToDictionary(gate => gate.Id, gate => gate.GateNumber);
    }

    private async Task<string?> ResolveGateNumberAsync(Flight flight, CancellationToken cancellationToken)
    {
        if (flight.AssignedGateId is not { } gateId)
        {
            return null;
        }

        var gate = await unitOfWork.Gates.GetByIdAsync(gateId, cancellationToken);
        return gate?.GateNumber;
    }

    private static string? ResolveGateNumber(Flight flight, IReadOnlyDictionary<int, string> gateNumbers) =>
        flight.AssignedGateId is { } gateId && gateNumbers.TryGetValue(gateId, out var gateNumber)
            ? gateNumber
            : null;

    private async Task NotifyAsync(FlightResponseDto flight, Gate? gate, CancellationToken cancellationToken)
    {
        await NotifyFlightAsync(flight, cancellationToken);

        if (gate is not null)
        {
            await NotifyGateAsync(gate, cancellationToken);
        }
    }

    // Broadcast failures are swallowed on purpose. The write already succeeded, and a
    // dropped WebSocket must not turn a completed assignment into an error for the caller;
    // the next reconnect refetches the board anyway.
    private async Task NotifyFlightAsync(FlightResponseDto flight, CancellationToken cancellationToken)
    {
        try
        {
            await notifier.FlightUpdatedAsync(flight, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to broadcast flight {FlightId}", flight.Id);
        }
    }

    private async Task NotifyGateAsync(Gate gate, CancellationToken cancellationToken)
    {
        try
        {
            await notifier.GateUpdatedAsync(gate.ToDto(), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to broadcast gate {GateNumber}", gate.GateNumber);
        }
    }
}
