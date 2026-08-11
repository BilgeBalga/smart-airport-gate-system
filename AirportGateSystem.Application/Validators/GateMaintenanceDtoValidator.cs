using AirportGateSystem.Application.DTOs;
using FluentValidation;

namespace AirportGateSystem.Application.Validators;

public class GateMaintenanceDtoValidator : AbstractValidator<GateMaintenanceDto>
{
    public GateMaintenanceDtoValidator()
    {
        // Bounded so a note cannot become an unbounded blob written straight to the log.
        RuleFor(dto => dto.Reason)
            .MaximumLength(200).WithMessage("Reason cannot exceed 200 characters.")
            .When(dto => dto.Reason is not null);

        // Taking a stand out of service is disruptive and rarely undone by the same person,
        // so the record has to say why. Returning it to service needs no justification.
        RuleFor(dto => dto.Reason)
            .NotEmpty()
            .When(dto => !dto.IsOperational)
            .WithMessage("A reason is required when taking a gate out of service.");
    }
}
