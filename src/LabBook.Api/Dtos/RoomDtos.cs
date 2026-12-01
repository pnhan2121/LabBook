using System.ComponentModel.DataAnnotations;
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
    [Required, StringLength(50, MinimumLength = 2)] string Name,
    [Required, StringLength(50)] string Building,
    [Range(1, 200)] int Capacity,
    [EnumDataType(typeof(RoomType))] RoomType Type,
    bool HasProjector);

/// <summary>Dữ liệu client gửi lên khi sửa phòng (PUT = gửi lại toàn bộ thông tin).</summary>
public record UpdateRoomRequest(
    [Required, StringLength(50, MinimumLength = 2)] string Name,
    [Required, StringLength(50)] string Building,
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
