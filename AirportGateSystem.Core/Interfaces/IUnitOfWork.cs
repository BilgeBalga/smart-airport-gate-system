using AirportGateSystem.Core.Entities;

namespace AirportGateSystem.Core.Interfaces;

/// <summary>
/// Groups the repositories behind a single transactional boundary: assigning a
/// flight to a gate touches both aggregates and must be committed atomically.
/// </summary>
public interface IUnitOfWork
{
    IGenericRepository<Gate> Gates { get; }

    IGenericRepository<Flight> Flights { get; }

    Task<int> CommitAsync(CancellationToken cancellationToken = default);
}
