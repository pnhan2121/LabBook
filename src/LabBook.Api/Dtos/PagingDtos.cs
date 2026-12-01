using System.ComponentModel.DataAnnotations;

namespace LabBook.Api.Dtos;

/// <summary>
/// Tham số phân trang chung, đọc từ query string: ?page=2&amp;pageSize=10.
/// Giới hạn pageSize để client không lấy cả bảng trong một request (?pageSize=1000000).
/// </summary>
public class PageQuery
{
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}

/// <summary>
/// Kết quả một trang. Trả kèm tổng số bản ghi và tổng số trang để frontend (M6) vẽ thanh phân trang
/// mà không phải gọi thêm API.
/// </summary>
public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
