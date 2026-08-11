using AirportGateSystem.Core.Entities;
using AirportGateSystem.Core.Interfaces;
using AirportGateSystem.Data.Context;

namespace AirportGateSystem.Data.Repositories;

public sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
    private IGenericRepository<Gate>? _gates;
    private IGenericRepository<Flight>? _flights;

    // Both repositories are built over the same injected context, which is what makes
    // them share one change tracker — the precondition for CommitAsync being atomic.
    // Building them lazily is a side benefit, not the point.
    public IGenericRepository<Gate> Gates => _gates ??= new GenericRepository<Gate>(context);

    public IGenericRepository<Flight> Flights => _flights ??= new GenericRepository<Flight>(context);

    public Task<int> CommitAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
