using LabBook.Api.Dtos;

namespace LabBook.Api.Services;

/// <summary>
/// Interface = "hợp đồng" mô tả service làm được gì.
/// Controller chỉ biết tới interface này, không biết bên trong dùng EF Core hay gì khác
/// -> dễ thay thế, dễ viết test (M5).
/// </summary>
public interface IRoomService
{
    Task<IReadOnlyList<RoomResponse>> GetAllAsync();
    Task<RoomResponse?> GetByIdAsync(int id);
    Task<RoomResponse> CreateAsync(CreateRoomRequest request);
    Task<RoomResponse?> UpdateAsync(int id, UpdateRoomRequest request);
    Task<bool> DeactivateAsync(int id);
}
