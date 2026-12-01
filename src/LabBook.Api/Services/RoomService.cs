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
public class RoomService(AppDbContext db, CampusClock clock) : IRoomService
{
    public async Task<PagedResponse<RoomResponse>> GetAllAsync(RoomQuery query)
    {
        // IQueryable: mới chỉ "mô tả" câu truy vấn, chưa chạy. Mỗi Where nối thêm điều kiện vào
        // mệnh đề WHERE; SQL chỉ thực sự được gửi đi trong ToPagedResponseAsync.
        // AsNoTracking: chỉ đọc, không cần EF Core theo dõi thay đổi -> nhanh hơn.
        var rooms = db.Rooms.AsNoTracking().Where(r => r.IsActive);

        if (query.Type is { } type)
        {
            rooms = rooms.Where(r => r.Type == type);
        }

        if (query.MinCapacity is { } minCapacity)
        {
            rooms = rooms.Where(r => r.Capacity >= minCapacity);
        }

        if (!string.IsNullOrWhiteSpace(query.Building))
        {
            // So khớp nguyên tên tòa nhà, không phân biệt hoa thường ("alpha" = "Alpha")
            var building = query.Building.Trim().ToLower();
            rooms = rooms.Where(r => r.Building.ToLower() == building);
        }

        return await rooms
            .OrderBy(r => r.Name)
            .ThenBy(r => r.Id)
            .Select(r => new RoomResponse(r.Id, r.Name, r.Building, r.Capacity, r.Type, r.HasProjector, r.IsActive))
            .ToPagedResponseAsync(query);
    }

    public async Task<RoomResponse> GetByIdAsync(int id)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id) ?? throw RoomNotFound(id);
        return room.ToResponse();
    }

    public async Task<RoomScheduleResponse> GetScheduleAsync(int id, DateOnly? date)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id) ?? throw RoomNotFound(id);

        // Không truyền ?date= thì lấy hôm nay theo giờ Việt Nam (không phải theo giờ của server)
        var day = date ?? DateOnly.FromDateTime(clock.Now);
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        var nextDayStart = dayStart.AddDays(1);

        // Lấy cả Pending lẫn Approved: lượt Pending cũng đang giữ chỗ (BR-01),
        // sinh viên cần thấy để không chọn trúng khung đó rồi bị 409.
        // Khoảng [dayStart, nextDayStart) thay vì so b.StartTime.Date == day: giữ được index (RoomId, StartTime).
        var slots = await db.Bookings
            .AsNoTracking()
            .Where(b => b.RoomId == id
                        && BookingRules.ActiveStatuses.Contains(b.Status)
                        && b.StartTime >= dayStart
                        && b.StartTime < nextDayStart)
            .OrderBy(b => b.StartTime)
            .Select(b => new BookedSlotResponse(b.StartTime, b.EndTime, b.Status))
            .ToListAsync();

        return new RoomScheduleResponse(
            room.Id, room.Name, day, BookingRules.OpeningTime, BookingRules.ClosingTime, slots);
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

    public async Task<RoomResponse> UpdateAsync(int id, UpdateRoomRequest request)
    {
        var room = await db.Rooms.FindAsync(id) ?? throw RoomNotFound(id);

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

    public async Task DeactivateAsync(int id)
    {
        var room = await db.Rooms.FindAsync(id) ?? throw RoomNotFound(id);

        room.IsActive = false; // soft delete
        await db.SaveChangesAsync();
    }

    private static NotFoundException RoomNotFound(int id) =>
        new("Room not found", $"Room with id {id} does not exist.");

    /// <summary>
    /// Quy tắc nghiệp vụ: tên phòng không được trùng (không phân biệt hoa thường).
    /// Kiểm tra TRƯỚC khi ghi để trả lỗi 409 rõ ràng. Nếu hai request cùng lúc vẫn lọt qua đây,
    /// index unique ở DB sẽ chặn và GlobalExceptionHandler đổi lỗi đó thành 409.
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
