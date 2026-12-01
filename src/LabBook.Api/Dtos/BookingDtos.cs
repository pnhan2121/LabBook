using System.ComponentModel.DataAnnotations;
using LabBook.Api.Common;
using System.Linq.Expressions;
using LabBook.Api.Entities;

namespace LabBook.Api.Dtos;

/// <summary>
/// Dữ liệu client gửi lên khi đặt phòng.
/// StartTime/EndTime nên gửi dạng giờ Việt Nam không kèm múi giờ, vd. "2026-12-03T09:00:00".
/// Validation ở đây chỉ kiểm tra hình thức; các quy tắc BR nằm trong BookingService.
/// </summary>
public record CreateBookingRequest(
    [Range(1, int.MaxValue)] int RoomId,
    [Required] DateTime? StartTime,
    [Required] DateTime? EndTime,
    [Required, TrimmedStringLength(200, MinimumLength = 3)] string Purpose);

/// <summary>
/// Bộ lọc cho GET /api/bookings (Admin): ?status=Pending&amp;roomId=1&amp;date=2026-12-03&amp;page=1.
/// date lọc theo ngày bắt đầu của lượt đặt (giờ Việt Nam).
/// </summary>
public class BookingQuery : PageQuery
{
    public BookingStatus? Status { get; init; }

    [Range(1, int.MaxValue)]
    public int? RoomId { get; init; }

    public DateOnly? Date { get; init; }
}

/// <summary>
/// Dữ liệu trả về. Kèm tên phòng và tên người đặt để client hiển thị luôn,
/// không phải gọi thêm API. Không chứa thông tin nhạy cảm của User.
/// </summary>
public record BookingResponse(
    int Id,
    int RoomId,
    string RoomName,
    int UserId,
    string UserFullName,
    DateTime StartTime,
    DateTime EndTime,
    string Purpose,
    BookingStatus Status,
    DateTime CreatedAt);

public static class BookingMappings
{
    /// <summary>
    /// Dạng Expression để EF Core dịch được sang SQL: chỉ SELECT đúng các cột cần,
    /// JOIN sang Rooms/Users lấy tên, không phải Include cả entity.
    /// Dùng chung cho mọi truy vấn danh sách để không lặp lại đoạn new BookingResponse(...).
    /// </summary>
    public static readonly Expression<Func<Booking, BookingResponse>> Projection = b => new BookingResponse(
        b.Id, b.RoomId, b.Room.Name, b.UserId, b.User.FullName,
        b.StartTime, b.EndTime, b.Purpose, b.Status, b.CreatedAt);

    private static readonly Func<Booking, BookingResponse> CompiledProjection = Projection.Compile();

    /// <summary>Dùng cho entity đã nằm trong bộ nhớ (cần Room và User đã được nạp).</summary>
    public static BookingResponse ToResponse(this Booking b) => CompiledProjection(b);
}
