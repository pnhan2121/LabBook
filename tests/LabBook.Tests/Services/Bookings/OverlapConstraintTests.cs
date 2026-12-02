using LabBook.Api.Data;
using LabBook.Api.Entities;
using LabBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LabBook.Tests.Services.Bookings;

/// <summary>
/// Exclusion constraint EX_Bookings_NoOverlap: chốt chặn BR-01 ở tầng database.
/// Ghi thẳng vào DB (không qua service) để chắc chắn chính database từ chối, không phải code C#.
/// Phải khớp đúng logic BR-01 của service: chặn đủ những gì cần chặn và không chặn nhầm.
/// </summary>
public class OverlapConstraintTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Theory]
    [InlineData(BookingStatus.Pending, BookingStatus.Pending)]
    [InlineData(BookingStatus.Pending, BookingStatus.Approved)]
    [InlineData(BookingStatus.Approved, BookingStatus.Approved)]
    public async Task Database_rejects_overlapping_active_bookings_in_the_same_room(
        BookingStatus existing, BookingStatus incoming)
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), existing);

        var act = () => SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(12), incoming);

        var error = await act.Should().ThrowAsync<DbUpdateException>();
        error.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(AppDbContext.BookingOverlapConstraint);
    }

    [Fact]
    public async Task Database_allows_back_to_back_bookings()
    {
        // tsrange nửa mở [start, end): 11:00 kết thúc và 11:00 bắt đầu không bị coi là giao nhau
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(11), TestTime.Tomorrow(12));
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(8), TestTime.Tomorrow(9));
    }

    [Theory]
    [InlineData(BookingStatus.Rejected)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task Database_allows_overlap_with_rejected_or_cancelled_bookings(BookingStatus inactive)
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), inactive);
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11), inactive);

        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
    }

    [Fact]
    public async Task Database_allows_the_same_time_in_different_rooms()
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        await SeedBookingAsync(Seed.BinhId, Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
    }

    [Fact]
    public async Task Constraint_also_applies_when_status_changes_back_to_active()
    {
        // Constraint được kiểm tra cả khi UPDATE, không chỉ INSERT: lượt đã hủy không "sống lại" chồng lên lượt khác được
        var cancelled = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11),
            BookingStatus.Cancelled);
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        await using var db = NewDbContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == cancelled.Id);
        booking.Status = BookingStatus.Pending;

        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }
}
