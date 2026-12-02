using LabBook.Api.Common;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Services.Bookings;

/// <summary>
/// Admin duyệt/từ chối: BR-06 (chỉ Pending mới chuyển trạng thái được) và BR-08 (kiểm tra lại trùng lịch khi duyệt).
/// Việc "chỉ Admin được gọi" do [Authorize(Roles = "Admin")] ở controller lo, được test ở Integration/.
/// </summary>
public class ReviewBookingTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private BookingService Service => new(Db, Clock);

    [Fact]
    public async Task BR06_pending_booking_can_be_approved()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.ApproveAsync(booking.Id);

        result.Status.Should().Be(BookingStatus.Approved);
        result.RoomName.Should().Be("Lab 301");
        await using var db = NewDbContext();
        (await db.Bookings.FindAsync(booking.Id))!.Status.Should().Be(BookingStatus.Approved);
    }

    [Fact]
    public async Task BR06_pending_booking_can_be_rejected()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.RejectAsync(booking.Id);

        result.Status.Should().Be(BookingStatus.Rejected);
        await using var db = NewDbContext();
        (await db.Bookings.FindAsync(booking.Id))!.Status.Should().Be(BookingStatus.Rejected);
    }

    [Theory]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task BR06_only_pending_bookings_can_be_approved(BookingStatus status)
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), status);

        var act = () => Service.ApproveAsync(booking.Id);

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Booking cannot be approved");
    }

    [Theory]
    [InlineData(BookingStatus.Approved)]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task BR06_only_pending_bookings_can_be_rejected(BookingStatus status)
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), status);

        var act = () => Service.RejectAsync(booking.Id);

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Booking cannot be rejected");
    }

    [Fact]
    public async Task Booking_that_has_already_started_cannot_be_approved()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        Time.SetUtcNow(TestTime.UtcNow.AddDays(1).AddHours(1)); // 09:00 ngày mai

        var act = () => Service.ApproveAsync(booking.Id);

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Booking has already started");
    }

    // ===================== BR-08 =====================

    [Fact]
    public async Task BR08_cannot_approve_when_an_overlapping_booking_is_already_approved()
    {
        // Hai lượt Pending chồng giờ: exclusion constraint không cho tồn tại, nên gỡ constraint trên database
        // riêng của test này để kiểm tra lớp bảo vệ thứ hai trong ApproveAsync
        await DropOverlapConstraintAsync();
        var first = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        var second = await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(12));

        await Service.ApproveAsync(first.Id);
        var act = () => Service.ApproveAsync(second.Id);

        await act.Should().ThrowAsync<ConflictException>()
            .Where(e => e.Title == "Booking conflict")
            .WithMessage("Lab 301 is already booked from 09:00 to 11:00 on 2026-12-08.");

        await using var db = NewDbContext();
        (await db.Bookings.FindAsync(second.Id))!.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task BR08_overlapping_pending_booking_does_not_block_approval()
    {
        // Chỉ so với lượt ĐÃ DUYỆT: nếu so cả Pending thì hai lượt Pending trùng nhau sẽ chặn lẫn nhau,
        // không lượt nào duyệt được
        await DropOverlapConstraintAsync();
        var first = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(12));

        var result = await Service.ApproveAsync(first.Id);

        result.Status.Should().Be(BookingStatus.Approved);
    }

    [Fact]
    public async Task BR08_approved_booking_in_another_room_does_not_block_approval()
    {
        await SeedBookingAsync(Seed.BinhId, Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(11), BookingStatus.Approved);
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.ApproveAsync(booking.Id);

        result.Status.Should().Be(BookingStatus.Approved);
    }

    [Fact]
    public async Task Unknown_booking_returns_not_found()
    {
        await FluentActions.Awaiting(() => Service.ApproveAsync(999)).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Service.RejectAsync(999)).Should().ThrowAsync<NotFoundException>();
    }
}
