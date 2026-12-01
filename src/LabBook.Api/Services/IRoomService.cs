using LabBook.Api.Dtos;

namespace LabBook.Api.Services;

/// <summary>
/// Interface = "hợp đồng" mô tả service làm được gì.
/// Controller chỉ biết tới interface này, không biết bên trong dùng EF Core hay gì khác
/// -> dễ thay thế, dễ viết test (M5).
/// Không tìm thấy phòng -> throw NotFoundException (404), không trả null.
/// </summary>
public interface IRoomService
{
    Task<PagedResponse<RoomResponse>> GetAllAsync(RoomQuery query);
    Task<RoomResponse> GetByIdAsync(int id);
    Task<RoomScheduleResponse> GetScheduleAsync(int id, DateOnly? date);
    Task<RoomResponse> CreateAsync(CreateRoomRequest request);
    Task<RoomResponse> UpdateAsync(int id, UpdateRoomRequest request);
    Task DeactivateAsync(int id);
}
