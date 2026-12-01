using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Api.Services;

/// <summary>
/// Toàn bộ quy tắc đặt phòng (BR-01 đến BR-07) nằm ở đây.
/// Mỗi quy tắc vi phạm thì throw một AppException có mã HTTP tương ứng.
/// </summary>
public class BookingService(AppDbContext db, CampusClock clock) : IBookingService
{
    public async Task<BookingResponse> CreateAsync(int callerId, CreateBookingRequest request)
    {
        var caller = await GetCallerAsync(callerId);

        // [Required] ở DTO đã chặn null, nên .Value ở đây an toàn
        var start = CampusClock.ToCampusTime(request.StartTime!.Value);
        var end = CampusClock.ToCampusTime(request.EndTime!.Value);
        var now = clock.Now;

        // Thứ tự kiểm tra: lỗi rẻ (chỉ cần dữ liệu request) trước, lỗi cần truy vấn DB sau
        EnsureValidDuration(start, end);           // BR-02
        EnsureWithinBookingWindow(start, end, now); // BR-03

        var room = await db.Rooms.FindAsync(request.RoomId)
            ?? throw new NotFoundException("Room not found", $"Room with id {request.RoomId} does not exist.");

        // BR-05
        if (!room.IsActive)
        {
            throw new BadRequestException("Room is not available", $"{room.Name} is currently not open for booking.");
        }

        // BR-04: Admin không bị giới hạn vì có thể đặt hộ cho sự kiện chung
        if (caller.Role == UserRole.Student)
        {
            await EnsureUnderUpcomingLimitAsync(caller.Id, now);
        }

        await EnsureNoOverlapAsync(room, start, end); // BR-01

        var booking = new Booking
        {
            RoomId = room.Id,
            UserId = caller.Id,
            StartTime = start,
            EndTime = end,
            Purpose = request.Purpose.Trim(),
            Status = BookingStatus.Pending, // BR-06: lượt mới luôn chờ duyệt
            CreatedAt = clock.UtcNow
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        // Gán navigation để map ra DTO mà không phải truy vấn lại
        booking.Room = room;
        booking.User = caller;
        return booking.ToResponse();
    }

    public async Task<IReadOnlyList<BookingResponse>> GetMyBookingsAsync(int callerId)
    {
        await GetCallerAsync(callerId);

        return await db.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == callerId)
            .OrderByDescending(b => b.StartTime)
            .Select(b => new BookingResponse(
                b.Id, b.RoomId, b.Room.Name, b.UserId, b.User.FullName,
                b.StartTime, b.EndTime, b.Purpose, b.Status, b.CreatedAt))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<BookingResponse>> GetAllAsync(int callerId)
    {
        var caller = await GetCallerAsync(callerId);
        if (caller.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Forbidden", "Only admins can view all bookings.");
        }

        // Lọc theo status/roomId/date và phân trang sẽ thêm ở M4
        return await db.Bookings
            .AsNoTracking()
            .OrderByDescending(b => b.StartTime)
            .Select(b => new BookingResponse(
                b.Id, b.RoomId, b.Room.Name, b.UserId, b.User.FullName,
                b.StartTime, b.EndTime, b.Purpose, b.Status, b.CreatedAt))
            .ToListAsync();
    }

    public async Task<BookingResponse> CancelAsync(int callerId, int bookingId)
    {
        var caller = await GetCallerAsync(callerId);

        var booking = await db.Bookings
            .Include(b => b.Room)
            .Include(b => b.User)
            .FirstOrDefaultAsync(b => b.Id == bookingId)
            ?? throw new NotFoundException("Booking not found", $"Booking with id {bookingId} does not exist.");

        // BR-07: chỉ chủ lượt đặt hoặc Admin
        if (booking.UserId != caller.Id && caller.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Forbidden", "You can only cancel your own bookings.");
        }

        // Lượt đã bị từ chối/đã hủy thì không còn gì để hủy
        if (!BookingRules.ActiveStatuses.Contains(booking.Status))
        {
            throw new ConflictException("Booking cannot be cancelled",
                $"Only pending or approved bookings can be cancelled. Current status: {booking.Status}.");
        }

        // BR-07: chỉ hủy được trước giờ bắt đầu
        if (clock.Now >= booking.StartTime)
        {
            throw new BadRequestException("Booking has already started",
                "A booking can only be cancelled before its start time.");
        }

        booking.Status = BookingStatus.Cancelled;
        await db.SaveChangesAsync();
        return booking.ToResponse();
    }

    // ===================== Các quy tắc nghiệp vụ =====================

    /// <summary>
    /// Tạm thời ở M2: xác định người gọi bằng id trong header. Id không tồn tại -> 401.
    /// </summary>
    private async Task<User> GetCallerAsync(int callerId)
    {
        return await db.Users.FindAsync(callerId)
            ?? throw new UnauthorizedException("Unknown user", $"User with id {callerId} does not exist.");
    }

    /// <summary>BR-02: EndTime sau StartTime, thời lượng từ 30 phút đến 4 giờ.</summary>
    private static void EnsureValidDuration(DateTime start, DateTime end)
    {
        if (end <= start)
        {
            throw new BadRequestException("Invalid time range", "End time must be after start time.");
        }

        var duration = end - start;
        if (duration < BookingRules.MinDuration || duration > BookingRules.MaxDuration)
        {
            throw new BadRequestException("Invalid duration",
                $"Booking duration must be between {BookingRules.MinDuration.TotalMinutes:0} minutes " +
                $"and {BookingRules.MaxDuration.TotalHours:0} hours.");
        }
    }

    /// <summary>
    /// BR-03: nằm trong 07:00-22:00 của cùng một ngày, không ở quá khứ, không quá 14 ngày tới.
    /// </summary>
    private static void EnsureWithinBookingWindow(DateTime start, DateTime end, DateTime now)
    {
        // So với mốc 22:00 của ngày bắt đầu (không chỉ so giờ của end),
        // vì "02:00 hôm sau" có giờ nhỏ hơn 22:00 nhưng rõ ràng là ngoài khung
        var opening = start.Date + BookingRules.OpeningTime.ToTimeSpan();
        var closing = start.Date + BookingRules.ClosingTime.ToTimeSpan();
        if (start < opening || end > closing)
        {
            throw new BadRequestException("Outside opening hours",
                $"Bookings must be between {BookingRules.OpeningTime:HH\\:mm} and {BookingRules.ClosingTime:HH\\:mm}.");
        }

        if (start <= now)
        {
            throw new BadRequestException("Start time in the past", "Cannot book a time slot that has already started.");
        }

        // Tính theo ngày: hôm nay là ngày 1/12 thì đặt được tới hết ngày 15/12
        var lastBookableDate = now.Date.AddDays(BookingRules.MaxDaysInAdvance);
        if (start.Date > lastBookableDate)
        {
            throw new BadRequestException("Too far in advance",
                $"Bookings can be made at most {BookingRules.MaxDaysInAdvance} days in advance " +
                $"(until {lastBookableDate:yyyy-MM-dd}).");
        }
    }

    /// <summary>
    /// BR-04: tối đa 3 lượt Pending/Approved chưa kết thúc.
    /// Tính cả lượt đang diễn ra (EndTime > now), vì nó vẫn đang chiếm suất của sinh viên.
    /// </summary>
    private async Task EnsureUnderUpcomingLimitAsync(int userId, DateTime now)
    {
        var upcoming = await db.Bookings.CountAsync(b =>
            b.UserId == userId
            && BookingRules.ActiveStatuses.Contains(b.Status)
            && b.EndTime > now);

        if (upcoming >= BookingRules.MaxUpcomingBookingsPerStudent)
        {
            throw new ConflictException("Booking limit reached",
                $"You already have {upcoming} upcoming bookings. " +
                $"The maximum is {BookingRules.MaxUpcomingBookingsPerStudent}.");
        }
    }

    /// <summary>
    /// BR-01: hai khoảng [start, end) chồng nhau khi newStart &lt; existingEnd và newEnd &gt; existingStart.
    /// Dùng so sánh chặt nên 09:00-11:00 và 11:00-12:00 KHÔNG bị coi là trùng (đặt nối tiếp được).
    ///
    /// Lưu ý: kiểm tra rồi mới INSERT nên vẫn có race condition khi hai request đến cùng lúc.
    /// Cách xử lý triệt để (exclusion constraint btree_gist) được ghi lại cho milestone sau.
    /// </summary>
    private async Task EnsureNoOverlapAsync(Room room, DateTime start, DateTime end)
    {
        var clash = await db.Bookings
            .AsNoTracking()
            .Where(b => b.RoomId == room.Id
                        && BookingRules.ActiveStatuses.Contains(b.Status)
                        && start < b.EndTime
                        && end > b.StartTime)
            .OrderBy(b => b.StartTime)
            .FirstOrDefaultAsync();

        if (clash is not null)
        {
            throw new ConflictException("Booking conflict",
                $"{room.Name} is already booked from {clash.StartTime:HH:mm} to {clash.EndTime:HH:mm} " +
                $"on {clash.StartTime:yyyy-MM-dd}.");
        }
    }
}
