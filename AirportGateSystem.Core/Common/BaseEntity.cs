namespace AirportGateSystem.Core.Common;

/// <summary>
/// Identity contract for persisted entities. Exists so <c>IGenericRepository&lt;T&gt;</c>
/// can constrain <c>T</c> to something it is able to look up by key.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
}
