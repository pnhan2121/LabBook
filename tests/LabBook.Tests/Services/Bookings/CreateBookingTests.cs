using LabBook.Api.Common;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Tests.Services.Bookings;

/// <summary>
/// BookingService.CreateAsync: BR-01 đến BR-06.
/// "Bây giờ" luôn là 08:00 thứ Hai 07/12/2026 (xem TestTime); các lượt đặt mặc định vào ngày mai.
/// </summary>
public class CreateBookingTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private BookingService Service => new(Db, Clock);

    [Fact]
    public async Task Valid_request_creates_pending_booking()
    {
        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), "  Group study  "));

        result.Status.Should().Be(BookingStatus.Pending); // BR-06
        result.RoomName.Should().Be("Lab 301");
        result.UserId.Should().Be(Seed.AnId);
        result.Purpose.Should().Be("Group study");
        result.CreatedAt.Should().Be(TestTime.UtcNow.UtcDateTime);

        await using var db = NewDbContext();
        var saved = await db.Bookings.SingleAsync();
        saved.Id.Should().Be(result.Id);
        saved.StartTime.Should().Be(TestTime.Tomorrow(9));
        saved.EndTime.Should().Be(TestTime.Tomorrow(11));
        saved.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task Utc_times_are_converted_to_campus_time()
    {
        // 02:00 UTC = 09:00 giờ Việt Nam
        var startUtc = new DateTime(2026, 12, 8, 2, 0, 0, DateTimeKind.Utc);
        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, startUtc, startUtc.AddHours(2)));

        result.StartTime.Should().Be(TestTime.Tomorrow(9));
        result.EndTime.Should().Be(TestTime.Tomorrow(11));
    }

    // ===================== BR-01: không trùng lịch =====================

    [Theory]
    [InlineData("10:00", "12:00")] // chồng phần cuối
    [InlineData("08:00", "09:30")] // chồng phần đầu
    [InlineData("09:30", "10:30")] // nằm gọn bên trong
    [InlineData("08:00", "12:00")] // bao trùm
    [InlineData("09:00", "11:00")] // trùng khít
    public async Task BR01_overlapping_booking_in_same_room_is_rejected(string start, string end)
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        await act.Should().ThrowAsync<ConflictException>()
            .Where(e => e.Title == "Booking conflict")
            .WithMessage("Lab 301 is already booked from 09:00 to 11:00 on 2026-12-08.");
    }

    [Theory]
    [InlineData("11:00", "12:00")] // bắt đầu đúng lúc lượt cũ kết thúc
    [InlineData("07:30", "09:00")] // kết thúc đúng lúc lượt cũ bắt đầu
    public async Task BR01_back_to_back_bookings_are_allowed(string start, string end)
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        result.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task BR01_approved_booking_also_blocks_the_slot()
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11),
            BookingStatus.Approved);

        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(12)));

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Theory]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task BR01_rejected_or_cancelled_bookings_do_not_hold_the_slot(BookingStatus status)
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), status);

        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        result.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task BR01_same_time_in_another_room_is_allowed()
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        result.RoomId.Should().Be(Seed.Lab302);
    }

    // ===================== BR-02: thời lượng 30 phút - 4 giờ =====================

    [Theory]
    [InlineData("10:00", "10:00")]
    [InlineData("11:00", "10:00")]
    public async Task BR02_end_not_after_start_is_rejected(string start, string end)
    {
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Invalid time range");
    }

    [Theory]
    [InlineData("10:00", "10:29")] // thiếu 1 phút
    [InlineData("10:00", "14:01")] // dư 1 phút
    public async Task BR02_duration_outside_30_minutes_to_4_hours_is_rejected(string start, string end)
    {
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        await act.Should().ThrowAsync<BadRequestException>()
            .Where(e => e.Title == "Invalid duration")
            .WithMessage("Booking duration must be between 30 minutes and 4 hours.");
    }

    [Theory]
    [InlineData("10:00", "10:30")] // đúng 30 phút
    [InlineData("10:00", "14:00")] // đúng 4 giờ
    public async Task BR02_duration_at_the_limits_is_allowed(string start, string end)
    {
        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        (result.EndTime - result.StartTime).Should().Be(TimeSpan.Parse(end) - TimeSpan.Parse(start));
    }

    // ===================== BR-03: 07:00-22:00, không quá khứ, tối đa 14 ngày =====================

    [Theory]
    [InlineData("06:30", "08:00")] // bắt đầu trước giờ mở cửa
    [InlineData("21:00", "22:30")] // kết thúc sau giờ đóng cửa
    public async Task BR03_booking_outside_opening_hours_is_rejected(string start, string end)
    {
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Outside opening hours");
    }

    [Fact]
    public async Task BR03_booking_crossing_midnight_is_rejected()
    {
        // 21:00 tới 01:00 hôm sau: đúng 4 giờ (qua BR-02) và giờ kết thúc "01:00" nhỏ hơn 22:00,
        // nhưng thực tế vượt quá giờ đóng cửa của ngày bắt đầu
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(21), TestTime.Tomorrow(21).AddHours(4)));

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Outside opening hours");
    }

    [Theory]
    [InlineData("07:00", "09:00")]
    [InlineData("20:00", "22:00")]
    public async Task BR03_booking_exactly_at_opening_or_closing_time_is_allowed(string start, string end)
    {
        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(start), TestTime.Tomorrow(end)));

        result.StartTime.Should().Be(TestTime.Tomorrow(start));
    }

    [Theory]
    [InlineData(7, 0)]  // đã qua
    [InlineData(8, 0)]  // đúng bây giờ (08:00) cũng coi là đã bắt đầu
    public async Task BR03_booking_starting_now_or_in_the_past_is_rejected(int hour, int minute)
    {
        var start = TestTime.Today(hour, minute);
        var act = () => Service.CreateAsync(Seed.AnId, Requests.Booking(Seed.Lab301, start, start.AddHours(1)));

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Start time in the past");
    }

    [Fact]
    public async Task BR03_booking_later_today_is_allowed()
    {
        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Today(8, 30), TestTime.Today(10)));

        result.StartTime.Should().Be(TestTime.Today(8, 30));
    }

    [Fact]
    public async Task BR03_booking_on_the_14th_day_ahead_is_allowed()
    {
        var start = TestTime.Today(21).AddDays(14); // 21/12, lúc 21:00
        var result = await Service.CreateAsync(Seed.AnId, Requests.Booking(Seed.Lab301, start, start.AddHours(1)));

        result.StartTime.Should().Be(start);
    }

    [Fact]
    public async Task BR03_booking_more_than_14_days_ahead_is_rejected()
    {
        var start = TestTime.Today(7).AddDays(15); // 22/12, lúc 07:00
        var act = () => Service.CreateAsync(Seed.AnId, Requests.Booking(Seed.Lab301, start, start.AddHours(1)));

        await act.Should().ThrowAsync<BadRequestException>()
            .Where(e => e.Title == "Too far in advance")
            .WithMessage("*until 2026-12-21*");
    }

    // ===================== BR-04: tối đa 3 lượt sắp tới =====================

    [Fact]
    public async Task BR04_student_with_3_upcoming_bookings_cannot_book_more()
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(11),
            BookingStatus.Approved);
        await SeedBookingAsync(Seed.AnId, Seed.Lab302, TestTime.Tomorrow(13), TestTime.Tomorrow(14));

        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Room205, TestTime.Tomorrow(15), TestTime.Tomorrow(16)));

        await act.Should().ThrowAsync<ConflictException>()
            .Where(e => e.Title == "Booking limit reached")
            .WithMessage("You already have 3 upcoming bookings. The maximum is 3.");
    }

    [Fact]
    public async Task BR04_booking_in_progress_still_counts_towards_the_limit()
    {
        // 07:30-09:00 hôm nay: đã bắt đầu (bây giờ là 08:00) nhưng chưa kết thúc
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Today(7, 30), TestTime.Today(9),
            BookingStatus.Approved);
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(11));

        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Room205, TestTime.Tomorrow(15), TestTime.Tomorrow(16)));

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Booking limit reached");
    }

    [Fact]
    public async Task BR04_finished_rejected_and_cancelled_bookings_do_not_count()
    {
        // Đã kết thúc (hôm qua, và sáng nay 07:00-08:00 vừa kết thúc đúng lúc này)
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Today(9).AddDays(-1), TestTime.Today(10).AddDays(-1),
            BookingStatus.Approved);
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Today(7), TestTime.Today(8), BookingStatus.Approved);
        // Sắp tới nhưng không còn hiệu lực
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10),
            BookingStatus.Rejected);
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(11),
            BookingStatus.Cancelled);
        // Hai lượt còn hiệu lực -> vẫn được đặt lượt thứ 3
        await SeedBookingAsync(Seed.AnId, Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AnId, Seed.Lab302, TestTime.Tomorrow(10), TestTime.Tomorrow(11));

        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Room205, TestTime.Tomorrow(15), TestTime.Tomorrow(16)));

        result.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task BR04_limit_is_per_student()
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(11));
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(11), TestTime.Tomorrow(12));

        var result = await Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Room205, TestTime.Tomorrow(15), TestTime.Tomorrow(16)));

        result.UserId.Should().Be(Seed.AnId);
    }

    [Fact]
    public async Task BR04_admin_is_not_limited()
    {
        await SeedBookingAsync(Seed.AdminId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AdminId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(11));
        await SeedBookingAsync(Seed.AdminId, Seed.Lab301, TestTime.Tomorrow(11), TestTime.Tomorrow(12));

        var result = await Service.CreateAsync(Seed.AdminId,
            Requests.Booking(Seed.Room205, TestTime.Tomorrow(15), TestTime.Tomorrow(16)));

        result.UserId.Should().Be(Seed.AdminId);
    }

    // ===================== BR-05: phòng bị ẩn =====================

    [Fact]
    public async Task BR05_inactive_room_cannot_be_booked()
    {
        await using (var db = NewDbContext())
        {
            var room = await db.Rooms.FindAsync(Seed.Lab301);
            room!.IsActive = false;
            await db.SaveChangesAsync();
        }

        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        await act.Should().ThrowAsync<BadRequestException>()
            .Where(e => e.Title == "Room is not available")
            .WithMessage("Lab 301 is currently not open for booking.");
    }

    // ===================== Dữ liệu không tồn tại =====================

    [Fact]
    public async Task Unknown_room_returns_not_found()
    {
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(999, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        await act.Should().ThrowAsync<NotFoundException>().Where(e => e.Title == "Room not found");
    }

    [Fact]
    public async Task Unknown_caller_is_unauthorized()
    {
        // Token còn hạn nhưng user đã bị xóa khỏi DB
        var act = () => Service.CreateAsync(999,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Failed_request_does_not_save_anything()
    {
        var act = () => Service.CreateAsync(Seed.AnId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(6), TestTime.Tomorrow(8)));
        await act.Should().ThrowAsync<BadRequestException>();

        await using var db = NewDbContext();
        (await db.Bookings.CountAsync()).Should().Be(0);
    }
}
