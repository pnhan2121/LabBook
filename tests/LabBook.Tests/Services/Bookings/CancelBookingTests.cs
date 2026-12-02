using LabBook.Api.Common;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Services.Bookings;

/// <summary>BR-07: chỉ chủ lượt đặt hoặc Admin được hủy, và chỉ trước giờ bắt đầu.</summary>
public class CancelBookingTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private BookingService Service => new(Db, Clock);

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Approved)]
    public async Task BR07_owner_can_cancel_an_active_booking(BookingStatus status)
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), status);

        var result = await Service.CancelAsync(Seed.AnId, booking.Id);

        result.Status.Should().Be(BookingStatus.Cancelled);
        await using var db = NewDbContext();
        (await db.Bookings.FindAsync(booking.Id))!.Status.Should().Be(BookingStatus.Cancelled);
    }

    [Fact]
    public async Task BR07_admin_can_cancel_someone_elses_booking()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var result = await Service.CancelAsync(Seed.AdminId, booking.Id);

        result.Status.Should().Be(BookingStatus.Cancelled);
    }

    [Fact]
    public async Task BR07_another_student_cannot_cancel()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        var act = () => Service.CancelAsync(Seed.BinhId, booking.Id);

        await act.Should().ThrowAsync<ForbiddenException>();
        await using var db = NewDbContext();
        (await db.Bookings.FindAsync(booking.Id))!.Status.Should().Be(BookingStatus.Pending);
    }

    [Theory]
    [InlineData(0)]   // đúng giờ bắt đầu
    [InlineData(30)]  // đang diễn ra
    [InlineData(180)] // đã kết thúc
    public async Task BR07_cannot_cancel_once_the_booking_has_started(int minutesAfterStart)
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11),
            BookingStatus.Approved);

        // Tua đồng hồ tới 09:00 ngày mai (02:00 UTC) + số phút
        Time.SetUtcNow(TestTime.UtcNow.AddDays(1).AddHours(1).AddMinutes(minutesAfterStart));

        var act = () => Service.CancelAsync(Seed.AnId, booking.Id);

        await act.Should().ThrowAsync<BadRequestException>().Where(e => e.Title == "Booking has already started");
    }

    [Fact]
    public async Task BR07_can_cancel_one_minute_before_start()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        Time.SetUtcNow(TestTime.UtcNow.AddDays(1).AddHours(1).AddMinutes(-1)); // 08:59 ngày mai

        var result = await Service.CancelAsync(Seed.AnId, booking.Id);

        result.Status.Should().Be(BookingStatus.Cancelled);
    }

    [Theory]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task Inactive_booking_cannot_be_cancelled_again(BookingStatus status)
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), status);

        var act = () => Service.CancelAsync(Seed.AnId, booking.Id);

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Booking cannot be cancelled");
    }

    [Fact]
    public async Task Cancelled_booking_frees_the_slot_for_others()
    {
        var booking = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        await Service.CancelAsync(Seed.AnId, booking.Id);

        var result = await Service.CreateAsync(Seed.BinhId,
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)));

        result.Status.Should().Be(BookingStatus.Pending);
    }

    [Fact]
    public async Task Unknown_booking_returns_not_found()
    {
        var act = () => Service.CancelAsync(Seed.AnId, 999);

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
