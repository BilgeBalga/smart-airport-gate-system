using AirportGateSystem.Application.DTOs;
using FluentValidation;

namespace AirportGateSystem.Application.Validators;

/// <summary>
/// The single source of truth for a valid arrival request. Data annotations were removed
/// from the DTO when this was introduced: two validation mechanisms means two places to
/// change, and they had already started to disagree on the minimum length.
/// </summary>
public class FlightCreateDtoValidator : AbstractValidator<FlightCreateDto>
{
    public FlightCreateDtoValidator()
    {
        RuleFor(dto => dto.FlightNumber)
            .NotEmpty().WithMessage("Flight number is required.")
            .MinimumLength(3).WithMessage("Flight number must be at least 3 characters long.")
            .MaximumLength(10).WithMessage("Flight number cannot exceed 10 characters.");

        RuleFor(dto => dto.AircraftSize)
            .IsInEnum().WithMessage("Aircraft size must be either NarrowBody or WideBody.");

        RuleFor(dto => dto.FlightType)
            .IsInEnum().WithMessage("Flight type must be either Domestic or International.");

        RuleFor(dto => dto.ArrivalTime)
            .NotEmpty().WithMessage("Arrival time is required.");
    }
}
