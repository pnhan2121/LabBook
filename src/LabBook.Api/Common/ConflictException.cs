namespace LabBook.Api.Common;

/// <summary>
/// Ném ra khi một thao tác vi phạm ràng buộc nghiệp vụ kiểu "đã tồn tại / bị trùng".
/// GlobalExceptionHandler sẽ đổi exception này thành HTTP 409 Conflict.
/// (M2 sẽ dùng lại cho lỗi trùng lịch đặt phòng.)
/// </summary>
public class ConflictException(string title, string detail) : Exception(detail)
{
    public string Title { get; } = title;
}
