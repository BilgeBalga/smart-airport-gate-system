namespace AirportGateSystem.Core.Enums;

/// <summary>
/// Aircraft category a stand has to be able to take.
/// A gate can always serve an aircraft smaller than its own rating.
/// </summary>
public enum AircraftSize
{
    /// <summary>Single-aisle aircraft such as an A320 or B737. Fits any stand.</summary>
    NarrowBody = 1,

    /// <summary>Twin-aisle aircraft such as an A330 or B777. Requires a wide-body stand.</summary>
    WideBody = 2
}
