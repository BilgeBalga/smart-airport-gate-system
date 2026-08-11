using System.Linq.Expressions;
using AirportGateSystem.Core.Common;
using AirportGateSystem.Core.Interfaces;
using AirportGateSystem.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace AirportGateSystem.Data.Repositories;

public class GenericRepository<T>(AppDbContext context) : IGenericRepository<T> where T : BaseEntity
{
    private readonly DbSet<T> _entities = context.Set<T>();

    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _entities.ToListAsync(cancellationToken);

    public async Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await _entities.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        await _entities.Where(predicate).ToListAsync(cancellationToken);

    public async Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        await _entities.FirstOrDefaultAsync(predicate, cancellationToken);

    public async Task<int> CountAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default) =>
        await _entities.CountAsync(predicate, cancellationToken);

    public async Task<IReadOnlyList<T>> FindPagedAsync<TKey>(
        Expression<Func<T, bool>> predicate,
        Expression<Func<T, TKey>> orderBy,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        await _entities
            .Where(predicate)
            .OrderBy(orderBy)
            // Id breaks ties so rows cannot drift between pages when two entities share
            // the same sort key — arrivals in the same minute, for instance.
            .ThenBy(entity => entity.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default) =>
        await _entities.AddAsync(entity, cancellationToken);

    public void Update(T entity) => _entities.Update(entity);
}
