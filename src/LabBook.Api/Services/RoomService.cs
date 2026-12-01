using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Api.Services;

/// <summary>
/// Service = nơi chứa logic nghiệp vụ. Controller gọi vào đây, đây gọi xuống DbContext.
/// DbContext được "tiêm" vào qua constructor (Dependency Injection), không tự new.
/// </summary>
public class RoomService(AppDbContext db) : IRoomService
{
    public async Task<IReadOnlyList<RoomResponse>> GetAllAsync()
    {
        // Chỉ lấy phòng đang hoạt động, sắp xếp theo tên.
        // AsNoTracking: chỉ đọc, không cần EF Core theo dõi thay đổi -> nhanh hơn.
        return await db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Name)
            .Select(r => r.ToResponse())
            .ToListAsync();
    }

    public async Task<RoomResponse?> GetByIdAsync(int id)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        return room?.ToResponse();
    }

    public async Task<RoomResponse> CreateAsync(CreateRoomRequest request)
    {
        var name = request.Name.Trim();
        await EnsureNameIsUniqueAsync(name);

        var room = new Room
        {
            Name = name,
            Building = request.Building.Trim(),
            Capacity = request.Capacity,
            Type = request.Type,
            HasProjector = request.HasProjector,
            IsActive = true
        };

        db.Rooms.Add(room);
        await db.SaveChangesAsync(); // lúc này mới thực sự chạy lệnh INSERT

        return room.ToResponse();
    }

    public async Task<RoomResponse?> UpdateAsync(int id, UpdateRoomRequest request)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return null;

        var name = request.Name.Trim();
        await EnsureNameIsUniqueAsync(name, excludeId: id); // bỏ qua chính phòng đang sửa

        // EF Core đang "theo dõi" object room -> chỉ cần gán giá trị mới rồi SaveChanges
        room.Name = name;
        room.Building = request.Building.Trim();
        room.Capacity = request.Capacity;
        room.Type = request.Type;
        room.HasProjector = request.HasProjector;
        room.IsActive = request.IsActive;

        await db.SaveChangesAsync(); // EF Core tự sinh lệnh UPDATE cho các cột đã đổi
        return room.ToResponse();
    }

    public async Task<bool> DeactivateAsync(int id)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return false;

        room.IsActive = false; // soft delete
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// Quy tắc nghiệp vụ: tên phòng không được trùng (không phân biệt hoa thường).
    /// Kiểm tra TRƯỚC khi ghi để trả lỗi 409 rõ ràng, thay vì để database ném lỗi -> 500.
    /// </summary>
    private async Task EnsureNameIsUniqueAsync(string name, int? excludeId = null)
    {
        var normalized = name.ToLower();

        // EF Core dịch thành: SELECT EXISTS (... WHERE lower(name) = @p AND id <> @id)
        var exists = await db.Rooms.AnyAsync(r =>
            r.Name.ToLower() == normalized && (excludeId == null || r.Id != excludeId));

        if (exists)
        {
            throw new ConflictException("Room name already exists", $"A room named '{name}' already exists.");
        }
    }
}
