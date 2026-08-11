namespace AirportGateSystem.Application.Common;

/// <summary>
/// Standard envelope for paged endpoints. Returning a bare array would force every client
/// to guess whether more data exists; carrying the total here means the caller can render
/// pagination without a second round trip.
/// </summary>
/// <typeparam name="T">Item type of the page.</typeparam>
/// <param name="Items">The rows on this page.</param>
/// <param name="Page">1-based index of the page returned.</param>
/// <param name="PageSize">Maximum rows per page.</param>
/// <param name="TotalCount">Rows matching the filter across all pages.</param>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    /// <summary>Total pages available for the current filter and page size.</summary>
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;
}
