using System.ComponentModel.DataAnnotations;
using LabBook.Api.Common;
using LabBook.Api.Entities;

namespace LabBook.Api.Dtos;

// DTO (Data Transfer Object) = hình dạng dữ liệu đi VÀO và đi RA khỏi API.
// Tách riêng khỏi Entity để:
//  - không lộ cột nội bộ ra ngoài (sau này User có PasswordHash),
//  - client không tự gán được những field không được phép (Id, IsActive),
//  - đổi cấu trúc DB mà không làm vỡ API.

/// <summary>Dữ liệu trả về cho client.</summary>
public record RoomResponse(
    int Id,
    string Name,
    string Building,
    int Capacity,
    RoomType Type,
    bool HasProjector,
    bool IsActive);

/// <summary>Dữ liệu client gửi lên khi tạo phòng. Các attribute dùng để validate tự động.</summary>
public record CreateRoomRequest(
    [Required, TrimmedStringLength(50, MinimumLength = 2)] string Name,
    [Required, TrimmedStringLength(50)] string Building,
    [Range(1, 200)] int Capacity,
    [EnumDataType(typeof(RoomType))] RoomType Type,
    bool HasProjector);

/// <summary>Dữ liệu client gửi lên khi sửa phòng (PUT = gửi lại toàn bộ thông tin).</summary>
public record UpdateRoomRequest(
    [Required, TrimmedStringLength(50, MinimumLength = 2)] string Name,
    [Required, TrimmedStringLength(50)] string Building,
    [Range(1, 200)] int Capacity,
    [EnumDataType(typeof(RoomType))] RoomType Type,
    bool HasProjector,
    bool IsActive);

/// <summary>Chuyển Entity -> DTO. Viết tay cho dễ hiểu, chưa cần AutoMapper.</summary>
public static class RoomMappings
{
    public static RoomResponse ToResponse(this Room room) => new(
        room.Id, room.Name, room.Building, room.Capacity, room.Type, room.HasProjector, room.IsActive);
}

/// <summary>
/// Bộ lọc cho GET /api/rooms: ?type=Lab&amp;minCapacity=30&amp;building=Alpha&amp;page=1&amp;pageSize=20.
/// Tất cả đều không bắt buộc; bỏ trống thì không lọc theo tiêu chí đó.
/// </summary>
public class RoomQuery : PageQuery
{
    public RoomType? Type { get; init; }

    [Range(1, 200)]
    public int? MinCapacity { get; init; }

    [StringLength(50)]
    public string? Building { get; init; }
}

/// <summary>
/// Lịch một phòng trong một ngày. Chỉ trả khung giờ và trạng thái, KHÔNG trả ai đặt hay lý do,
/// vì endpoint này public (chưa đăng nhập cũng xem được).
/// </summary>
public record RoomScheduleResponse(
    int RoomId,
    string RoomName,
    DateOnly Date,
    TimeOnly OpeningTime,
    TimeOnly ClosingTime,
    IReadOnlyList<BookedSlotResponse> BookedSlots);

/// <summary>Một khung giờ đã có người giữ (Pending hoặc Approved).</summary>
public record BookedSlotResponse(DateTime StartTime, DateTime EndTime, BookingStatus Status);
