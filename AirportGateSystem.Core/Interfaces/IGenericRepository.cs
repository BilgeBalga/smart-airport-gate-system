using System.Linq.Expressions;
using AirportGateSystem.Core.Common;

namespace AirportGateSystem.Core.Interfaces;

/// <summary>
/// Persistence abstraction owned by the domain. Core deliberately has no EF Core
/// reference, so the storage technology can change without any business rule moving.
/// Write methods only stage changes — <see cref="IUnitOfWork.CommitAsync"/> persists them,
/// which is what keeps a multi-entity operation atomic.
/// </summary>
/// <remarks>
/// The surface stays limited to operations a use case actually calls. Paging is expressed
/// as skip/take plus a sort key rather than by handing back an <c>IQueryable</c>: the
/// caller gets the capability without taking a dependency on the query provider, which is
/// what would drag EF Core up into the Application layer.
/// </remarks>
public interface IGenericRepository<T> where T : BaseEntity
{
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ordered page of matching entities. The sort key is required because paging over an
    /// unordered set is not deterministic — the same row can appear on two pages.
    /// </summary>
    Task<IReadOnlyList<T>> FindPagedAsync<TKey>(
        Expression<Func<T, bool>> predicate,
        Expression<Func<T, TKey>> orderBy,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    void Update(T entity);
}
