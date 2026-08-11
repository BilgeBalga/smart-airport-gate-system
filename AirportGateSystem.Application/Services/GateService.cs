using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Exceptions;
using AirportGateSystem.Application.Interfaces;
using AirportGateSystem.Application.Mapping;
using AirportGateSystem.Core.Interfaces;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace AirportGateSystem.Application.Services;

public class GateService(
    IUnitOfWork unitOfWork,
    IValidator<GateMaintenanceDto> maintenanceValidator,
    IOperationsNotifier notifier,
    ILogger<GateService> logger) : IGateService
{
    public async Task<IReadOnlyList<GateDto>> GetAllGatesAsync(CancellationToken cancellationToken = default)
    {
        var gates = await unitOfWork.Gates.GetAllAsync(cancellationToken);

        return gates
            .OrderBy(gate => gate.GateNumber)
            .Select(gate => gate.ToDto())
            .ToList();
    }

    public async Task<GateDto> SetMaintenanceStateAsync(
        string gateNumber,
        GateMaintenanceDto dto,
        CancellationToken cancellationToken = default)
    {
        await maintenanceValidator.ValidateAndThrowAsync(dto, cancellationToken);

        // Looked up by designator rather than id: the operator holds a stand number, not a
        // database key, and forcing the client to translate would leak persistence detail.
        var gate = await unitOfWork.Gates.FirstOrDefaultAsync(
            candidate => candidate.GateNumber == gateNumber,
            cancellationToken)
            ?? throw new ResourceNotFoundException("Gate", gateNumber);

        gate.IsOperational = dto.IsOperational;

        // IsAvailable is deliberately untouched. If an aircraft is on the stand it stays
        // occupied, and taking the stand out of service must not fabricate a departure.
        unitOfWork.Gates.Update(gate);
        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Gate {GateNumber} {State}{Reason}",
            gate.GateNumber,
            dto.IsOperational ? "returned to service" : "taken out of service",
            string.IsNullOrWhiteSpace(dto.Reason) ? string.Empty : $": {dto.Reason}");

        var response = gate.ToDto();

        try
        {
            await notifier.GateUpdatedAsync(response, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to broadcast gate {GateNumber}", gate.GateNumber);
        }

        return response;
    }
}
