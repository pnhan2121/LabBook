using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

        // BR-01 và BR-04 đều theo kiểu "đọc DB để kiểm tra, rồi mới INSERT". Nếu nhiều request chạy song song,
        // tất cả có thể cùng đọc lúc chưa ai INSERT và cùng qua kiểm tra (race condition).
        // Cách xử lý: mở transaction và lấy khóa theo phòng (và theo sinh viên) TRƯỚC khi kiểm tra, để các request
        // cùng phòng/cùng sinh viên phải xếp hàng: request sau chỉ đọc sau khi request trước đã commit xong.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockAsync(LockScope.Room, room.Id);

        // BR-04: Admin không bị giới hạn vì có thể đặt hộ cho sự kiện chung
        if (caller.Role == UserRole.Student)
        {
            await LockAsync(LockScope.User, caller.Id);
            await EnsureUnderUpcomingLimitAsync(caller.Id, now);
        }

        await EnsureNoOverlapAsync(room, start, end, BookingRules.ActiveStatuses); // BR-01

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
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync(); // commit xong mới nhả khóa cho request đang chờ
        }
        catch (DbUpdateException ex) when (IsOverlapViolation(ex))
        {
            // Nhờ khóa ở trên, nhánh này bình thường không xảy ra. Nó chỉ chạy khi lượt đặt chồng giờ được ghi
            // bằng đường không lấy khóa (code sau này, thao tác tay trong DB); exclusion constraint chặn lại.
            // Transaction đã hỏng sau lỗi nên rollback trước, rồi kiểm tra lại để trả đúng thông báo
            // "đã có người đặt từ ... đến ..." như trường hợp trùng lịch thông thường.
            await transaction.RollbackAsync();
            db.Entry(booking).State = EntityState.Detached;
            await EnsureNoOverlapAsync(room, start, end, BookingRules.ActiveStatuses);

            // Hiếm: lượt thắng đã bị hủy ngay sau đó nên lần kiểm tra lại không còn thấy
            throw new ConflictException("Booking conflict",
                $"{room.Name} was just booked by someone else for an overlapping time. Please try again.");
        }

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
            .ThenByDescending(b => b.Id)
            .Select(BookingMappings.Projection)
            .ToListAsync();
    }

    public async Task<PagedResponse<BookingResponse>> GetAllAsync(BookingQuery query)
    {
        // Chỉ Admin gọi được, đã chặn bằng [Authorize(Roles = "Admin")] ở controller.
        // Nối điều kiện dần vào IQueryable, SQL chỉ chạy một lần ở cuối (xem RoomService.GetAllAsync)
        var bookings = db.Bookings.AsNoTracking();

        if (query.Status is { } status)
        {
            bookings = bookings.Where(b => b.Status == status);
        }

        if (query.RoomId is { } roomId)
        {
            bookings = bookings.Where(b => b.RoomId == roomId);
        }

        if (query.Date is { } date)
        {
            // Lọc theo khoảng [00:00 hôm đó, 00:00 hôm sau) để PostgreSQL dùng được index trên StartTime
            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            var nextDayStart = dayStart.AddDays(1);
            bookings = bookings.Where(b => b.StartTime >= dayStart && b.StartTime < nextDayStart);
        }

        return await bookings
            .OrderByDescending(b => b.StartTime)
            .ThenByDescending(b => b.Id)
            .Select(BookingMappings.Projection)
            .ToPagedResponseAsync(query);
    }

    public async Task<BookingResponse> CancelAsync(int callerId, int bookingId)
    {
        var caller = await GetCallerAsync(callerId);

        var booking = await LoadBookingAsync(bookingId);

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

    public async Task<BookingResponse> ApproveAsync(int bookingId)
    {
        var booking = await LoadBookingAsync(bookingId);
        EnsurePending(booking, "approved");

        // Duyệt một lượt đã qua giờ bắt đầu thì vô nghĩa, phòng đã không được dùng đúng lịch
        if (clock.Now >= booking.StartTime)
        {
            throw new BadRequestException("Booking has already started",
                "A booking can only be approved before its start time.");
        }

        // BR-08: kiểm tra lại BR-01 lúc duyệt, đảm bảo chưa có lượt nào khác ĐÃ ĐƯỢC DUYỆT chồng giờ.
        // Từ khi có exclusion constraint (xem AppDbContext.BookingOverlapConstraint), DB không còn cho phép
        // hai lượt Pending/Approved chồng giờ tồn tại cùng lúc, nên bước này là lớp bảo vệ thứ hai:
        // vẫn đúng kể cả khi sau này constraint bị đổi hoặc dữ liệu được ghi bằng đường khác.
        // Chỉ so với Approved (không so với Pending): nếu so cả Pending, hai lượt Pending trùng nhau
        // sẽ chặn lẫn nhau và không lượt nào duyệt được.
        await EnsureNoOverlapAsync(booking.Room, booking.StartTime, booking.EndTime,
            [BookingStatus.Approved], excludeBookingId: booking.Id);

        booking.Status = BookingStatus.Approved;
        await db.SaveChangesAsync();
        return booking.ToResponse();
    }

    public async Task<BookingResponse> RejectAsync(int bookingId)
    {
        var booking = await LoadBookingAsync(bookingId);
        EnsurePending(booking, "rejected");

        booking.Status = BookingStatus.Rejected;
        await db.SaveChangesAsync();
        return booking.ToResponse();
    }

    // ===================== Các quy tắc nghiệp vụ =====================

    /// <summary>Loại khóa, làm tham số thứ nhất của advisory lock để khóa phòng 5 và khóa user 5 không đụng nhau.</summary>
    private enum LockScope
    {
        Room = 1,
        User = 2
    }

    /// <summary>
    /// Advisory lock của PostgreSQL: khóa "theo quy ước" trên một cặp số, không khóa dòng hay bảng nào.
    /// Bản _xact tự nhả khi transaction commit/rollback, nên không thể quên mở khóa.
    ///
    /// Vì sao không chỉ dựa vào exclusion constraint: khi nhiều transaction cùng INSERT các dòng xung đột,
    /// chúng chờ lẫn nhau và PostgreSQL báo deadlock (40P01) sau 1 giây, thành lỗi 500 thay vì 409.
    /// Xếp hàng trước khi kiểm tra thì không có hai INSERT xung đột nào chạy song song.
    ///
    /// Luôn khóa phòng trước rồi mới khóa user, cùng một thứ tự ở mọi request, nên các khóa này không deadlock nhau.
    /// </summary>
    private async Task LockAsync(LockScope scope, int id)
    {
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(int)scope}, {id})");
    }

    /// <summary>Lỗi do exclusion constraint chặn trùng lịch (SQLSTATE 23P01), không phải lỗi DB nào khác.</summary>
    private static bool IsOverlapViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ExclusionViolation,
            ConstraintName: AppDbContext.BookingOverlapConstraint
        };

    private async Task<Booking> LoadBookingAsync(int bookingId)
    {
        return await db.Bookings
            .Include(b => b.Room)
            .Include(b => b.User)
            .FirstOrDefaultAsync(b => b.Id == bookingId)
            ?? throw new NotFoundException("Booking not found", $"Booking with id {bookingId} does not exist.");
    }

    /// <summary>BR-06: chỉ lượt đang Pending mới được chuyển sang Approved/Rejected.</summary>
    private static void EnsurePending(Booking booking, string action)
    {
        if (booking.Status != BookingStatus.Pending)
        {
            throw new ConflictException($"Booking cannot be {action}",
                $"Only pending bookings can be {action}. Current status: {booking.Status}.");
        }
    }

    /// <summary>
    /// Người gọi lấy từ token. Token còn hạn nhưng user đã bị xóa khỏi DB -> 401.
    /// Vai trò đọc lại từ DB (không tin claim trong token) vì BR-04 và BR-07 phụ thuộc vai trò hiện tại.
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
    /// Kiểm tra rồi mới INSERT nên bản thân hàm này không an toàn khi chạy song song: CreateAsync gọi nó
    /// sau khi đã lấy khóa theo phòng (LockAsync), và exclusion constraint trong DB là chốt chặn cuối.
    ///
    /// statuses: các trạng thái được coi là "đang giữ chỗ" khi so trùng (tạo mới: Pending + Approved,
    /// duyệt: chỉ Approved). excludeBookingId: bỏ qua chính lượt đang được duyệt.
    /// </summary>
    private async Task EnsureNoOverlapAsync(Room room, DateTime start, DateTime end,
        BookingStatus[] statuses, int? excludeBookingId = null)
    {
        var clash = await db.Bookings
            .AsNoTracking()
            .Where(b => b.RoomId == room.Id
                        && statuses.Contains(b.Status)
                        && (excludeBookingId == null || b.Id != excludeBookingId)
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
