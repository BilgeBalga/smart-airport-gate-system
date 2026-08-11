using AirportGateSystem.Application.DTOs;
using FluentValidation;

namespace AirportGateSystem.Application.Validators;

/// <summary>
/// Guards the paging window. An unbounded PageSize is a denial-of-service surface: one
/// request for a million rows costs the database, the serializer and the socket at once.
/// </summary>
public class FlightQueryParametersValidator : AbstractValidator<FlightQueryParameters>
{
    public const int MaxPageSize = 100;

    public FlightQueryParametersValidator()
    {
        RuleFor(parameters => parameters.Page)
            .GreaterThan(0).WithMessage("Page must be 1 or greater.");

        RuleFor(parameters => parameters.PageSize)
            .GreaterThan(0).WithMessage("Page size must be 1 or greater.")
            .LessThanOrEqualTo(MaxPageSize)
            .WithMessage($"Page size cannot exceed {MaxPageSize}.");

        // Rejected rather than ignored: a filter the server silently drops returns a page
        // the caller believes is filtered, which is worse than an error.
        RuleFor(parameters => parameters.Status)
            .IsInEnum().When(parameters => parameters.Status.HasValue)
            .WithMessage("Status must be Scheduled, Completed or Cancelled.");

        RuleFor(parameters => parameters.FlightType)
            .IsInEnum().When(parameters => parameters.FlightType.HasValue)
            .WithMessage("Flight type must be Domestic or International.");
    }
}
