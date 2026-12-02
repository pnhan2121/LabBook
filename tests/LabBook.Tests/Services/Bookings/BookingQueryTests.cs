using LabBook.Api.Common;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Services.Bookings;

/// <summary>Danh sách lượt đặt: "của tôi" (Student) và tất cả kèm bộ lọc, phân trang (Admin).</summary>
public class BookingQueryTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private BookingService Service => new(Db, Clock);

    [Fact]
    public async Task My_bookings_contains_only_the_callers_bookings_newest_first()
    {
        var early = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        var late = await SeedBookingAsync(Seed.AnId, Seed.Lab302, TestTime.Tomorrow(15), TestTime.Tomorrow(16),
            BookingStatus.Cancelled);
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(12), TestTime.Tomorrow(13));

        var result = await Service.GetMyBookingsAsync(Seed.AnId);

        result.Select(b => b.Id).Should().Equal(late.Id, early.Id);
        result[0].RoomName.Should().Be("Lab 302");
        result[0].UserFullName.Should().Be("Nguyen Van An");
    }

    [Fact]
    public async Task My_bookings_for_unknown_user_is_unauthorized()
    {
        await FluentActions.Awaiting(() => Service.GetMyBookingsAsync(999))
            .Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Get_all_filters_by_status_room_and_date()
    {
        var match = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(11), TestTime.Tomorrow(12), BookingStatus.Approved); // khác trạng thái
        await SeedBookingAsync(Seed.BinhId, Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(10)); // khác phòng
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9).AddDays(1), TestTime.Tomorrow(10).AddDays(1)); // khác ngày

        var result = await Service.GetAllAsync(new BookingQuery
        {
            Status = BookingStatus.Pending,
            RoomId = Seed.Lab301,
            Date = DateOnly.FromDateTime(TestTime.Tomorrow(0))
        });

        result.Items.Should().ContainSingle().Which.Id.Should().Be(match.Id);
        result.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Date_filter_includes_whole_day_from_midnight_to_midnight()
    {
        // Lượt 21:00-22:00 ngày mai thuộc ngày mai; lượt 07:00 ngày kia thì không
        var lateTomorrow = await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(21), TestTime.Tomorrow(22));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(7).AddDays(1), TestTime.Tomorrow(8).AddDays(1));

        var result = await Service.GetAllAsync(new BookingQuery { Date = DateOnly.FromDateTime(TestTime.Tomorrow(0)) });

        result.Items.Should().ContainSingle().Which.Id.Should().Be(lateTomorrow.Id);
    }

    [Fact]
    public async Task Get_all_is_paged_newest_first()
    {
        var ids = new List<int>();
        for (var hour = 9; hour < 14; hour++)
        {
            ids.Add((await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(hour), TestTime.Tomorrow(hour + 1))).Id);
        }
        ids.Reverse(); // mới nhất (giờ bắt đầu muộn nhất) lên đầu

        var page1 = await Service.GetAllAsync(new BookingQuery { Page = 1, PageSize = 2 });
        var page3 = await Service.GetAllAsync(new BookingQuery { Page = 3, PageSize = 2 });

        page1.Items.Select(b => b.Id).Should().Equal(ids[0], ids[1]);
        page1.TotalCount.Should().Be(5);
        page1.TotalPages.Should().Be(3);
        page3.Items.Select(b => b.Id).Should().Equal(ids[4]);
    }

    [Fact]
    public async Task Page_past_the_end_is_empty_not_an_error()
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));

        var result = await Service.GetAllAsync(new BookingQuery { Page = 5, PageSize = 20 });

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(1);
        result.TotalPages.Should().Be(1);
    }
}
