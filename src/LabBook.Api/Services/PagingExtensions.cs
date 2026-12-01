using LabBook.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Api.Services;

public static class PagingExtensions
{
    /// <summary>
    /// Chạy 2 câu SQL: COUNT(*) để biết tổng số bản ghi, và SELECT ... OFFSET/LIMIT để lấy một trang.
    /// query phải đã được OrderBy theo một thứ tự ổn định (có Id ở cuối), nếu không PostgreSQL
    /// có thể trả thứ tự khác nhau giữa các lần gọi và một bản ghi xuất hiện ở hai trang.
    /// </summary>
    public static async Task<PagedResponse<T>> ToPagedResponseAsync<T>(this IQueryable<T> query, PageQuery paging)
    {
        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((paging.Page - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalCount / (double)paging.PageSize);
        return new PagedResponse<T>(items, paging.Page, paging.PageSize, totalCount, totalPages);
    }
}
