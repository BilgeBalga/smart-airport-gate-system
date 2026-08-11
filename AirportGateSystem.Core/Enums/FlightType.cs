namespace AirportGateSystem.Core.Enums;

/// <summary>
/// Terminal the passengers are routed through. A flight and its gate must match
/// exactly: there is no customs and immigration path between the two terminals.
/// </summary>
public enum FlightType
{
    /// <summary>Domestic traffic, handled in Terminal 1 (B and C stands).</summary>
    Domestic = 1,

    /// <summary>International traffic, handled in Terminal 2 (A stands).</summary>
    International = 2
}
