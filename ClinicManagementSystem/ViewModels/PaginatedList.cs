using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.ViewModels;

/// <summary>A page of results plus the paging metadata the _Pagination partial needs.</summary>
public class PaginatedList<T> : List<T>
{
    public int PageIndex { get; }
    public int TotalPages { get; }
    public int TotalCount { get; }
    public int PageSize { get; }

    public PaginatedList(IEnumerable<T> items, int count, int pageIndex, int pageSize)
    {
        PageIndex = pageIndex;
        PageSize = pageSize;
        TotalCount = count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        AddRange(items);
    }

    public bool HasPreviousPage => PageIndex > 1;
    public bool HasNextPage => PageIndex < TotalPages;
    public int FirstItemIndex => TotalCount == 0 ? 0 : (PageIndex - 1) * PageSize + 1;
    public int LastItemIndex => Math.Min(PageIndex * PageSize, TotalCount);

    public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize)
    {
        var count = await source.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        pageIndex = Math.Clamp(pageIndex, 1, totalPages);
        var items = await source.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PaginatedList<T>(items, count, pageIndex, pageSize);
    }
}

/// <summary>Model for the shared _Pagination partial (keeps the current filters in the links).</summary>
public record PagerModel(int PageIndex, int TotalPages, int TotalCount, int FirstItem, int LastItem,
    string Action, IDictionary<string, string?> RouteValues, string? AjaxTarget = null);
