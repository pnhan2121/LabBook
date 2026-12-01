using System.ComponentModel.DataAnnotations;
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
    [Required, StringLength(200, MinimumLength = 3)] string Purpose);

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
    /// <summary>Cần Include Room và User trước khi gọi.</summary>
    public static BookingResponse ToResponse(this Booking b) => new(
        b.Id, b.RoomId, b.Room.Name, b.UserId, b.User.FullName,
        b.StartTime, b.EndTime, b.Purpose, b.Status, b.CreatedAt);
}
