using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.Application.DTOs;

/// <summary>Paging and filter options for the arrivals list.</summary>
public record FlightQueryParameters
{
    /// <summary>1-based page index.</summary>
    /// <example>1</example>
    public int Page { get; init; } = 1;

    /// <summary>Rows per page. Capped by the validator so a caller cannot request the whole table.</summary>
    /// <example>20</example>
    public int PageSize { get; init; } = 20;

    /// <summary>Restrict to one lifecycle state. Omit for all states.</summary>
    /// <example>Scheduled</example>
    public FlightStatus? Status { get; init; }

    /// <summary>Restrict to one terminal. Omit for both.</summary>
    /// <example>Domestic</example>
    public FlightType? FlightType { get; init; }
}
