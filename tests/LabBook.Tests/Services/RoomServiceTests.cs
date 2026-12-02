using LabBook.Api.Common;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Services;

/// <summary>
/// RoomService: CRUD, lọc/phân trang và lịch phòng.
/// 5 phòng seed: Lab 301 (Alpha, 40, Lab), Lab 302 (Alpha, 35, Lab), Room 205 (Beta, 30, Classroom),
/// Room 410 (Gamma, 60, Classroom), Meeting 101 (Delta, 10, MeetingRoom).
/// </summary>
public class RoomServiceTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private RoomService Service => new(Db, Clock);

    private static CreateRoomRequest NewRoom(string name = "Lab 501") =>
        new(name, "Epsilon", 25, RoomType.Lab, HasProjector: true);

    // ===================== Danh sách, lọc, phân trang =====================

    [Fact]
    public async Task List_returns_active_rooms_sorted_by_name()
    {
        var result = await Service.GetAllAsync(new RoomQuery());

        result.Items.Select(r => r.Name).Should().Equal("Lab 301", "Lab 302", "Meeting 101", "Room 205", "Room 410");
        result.TotalCount.Should().Be(Seed.RoomCount);
    }

    [Fact]
    public async Task List_hides_inactive_rooms()
    {
        await Service.DeactivateAsync(Seed.Lab302);

        var result = await Service.GetAllAsync(new RoomQuery());

        result.Items.Select(r => r.Id).Should().NotContain(Seed.Lab302);
        result.TotalCount.Should().Be(Seed.RoomCount - 1);
    }

    [Fact]
    public async Task List_filters_by_type_capacity_and_building()
    {
        (await Service.GetAllAsync(new RoomQuery { Type = RoomType.Classroom }))
            .Items.Select(r => r.Name).Should().Equal("Room 205", "Room 410");

        (await Service.GetAllAsync(new RoomQuery { MinCapacity = 40 }))
            .Items.Select(r => r.Name).Should().Equal("Lab 301", "Room 410");

        // Không phân biệt hoa thường và bỏ khoảng trắng thừa
        (await Service.GetAllAsync(new RoomQuery { Building = "  alpha " }))
            .Items.Select(r => r.Name).Should().Equal("Lab 301", "Lab 302");

        (await Service.GetAllAsync(new RoomQuery { Type = RoomType.Lab, MinCapacity = 36, Building = "Alpha" }))
            .Items.Select(r => r.Name).Should().Equal("Lab 301");
    }

    [Fact]
    public async Task List_is_paged()
    {
        var page = await Service.GetAllAsync(new RoomQuery { Page = 2, PageSize = 2 });

        page.Items.Select(r => r.Name).Should().Equal("Meeting 101", "Room 205");
        page.Page.Should().Be(2);
        page.PageSize.Should().Be(2);
        page.TotalCount.Should().Be(5);
        page.TotalPages.Should().Be(3);
    }

    // ===================== Chi tiết =====================

    [Fact]
    public async Task Get_by_id_returns_room_even_if_inactive()
    {
        await Service.DeactivateAsync(Seed.Lab301);

        var room = await Service.GetByIdAsync(Seed.Lab301);

        room.Name.Should().Be("Lab 301");
        room.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Get_by_unknown_id_returns_not_found()
    {
        await FluentActions.Awaiting(() => Service.GetByIdAsync(999)).Should().ThrowAsync<NotFoundException>();
    }

    // ===================== Thêm, sửa, ẩn =====================

    [Fact]
    public async Task Create_saves_trimmed_active_room()
    {
        var result = await Service.CreateAsync(NewRoom("  Lab 501  "));

        result.Name.Should().Be("Lab 501");
        result.IsActive.Should().BeTrue();
        // Id mới không đụng với Id 1-5 của dữ liệu seed
        result.Id.Should().BeGreaterThan(Seed.RoomCount);

        await using var db = NewDbContext();
        (await db.Rooms.FindAsync(result.Id))!.Building.Should().Be("Epsilon");
    }

    [Theory]
    [InlineData("Lab 301")]
    [InlineData("lab 301")]
    [InlineData("  LAB 301 ")]
    public async Task Create_with_existing_name_is_a_conflict(string name)
    {
        var act = () => Service.CreateAsync(NewRoom(name));

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Room name already exists");
    }

    [Fact]
    public async Task Update_changes_all_fields()
    {
        var result = await Service.UpdateAsync(Seed.Lab302,
            new UpdateRoomRequest("Lab 302B", "Beta", 50, RoomType.Classroom, HasProjector: true, IsActive: false));

        result.Should().BeEquivalentTo(new RoomResponse(Seed.Lab302, "Lab 302B", "Beta", 50, RoomType.Classroom, true, false));
    }

    [Fact]
    public async Task Update_can_keep_its_own_name()
    {
        var result = await Service.UpdateAsync(Seed.Lab301,
            new UpdateRoomRequest("LAB 301", "Alpha", 45, RoomType.Lab, HasProjector: true, IsActive: true));

        result.Name.Should().Be("LAB 301");
        result.Capacity.Should().Be(45);
    }

    [Fact]
    public async Task Update_to_another_rooms_name_is_a_conflict()
    {
        var act = () => Service.UpdateAsync(Seed.Lab301,
            new UpdateRoomRequest("lab 302", "Alpha", 40, RoomType.Lab, HasProjector: true, IsActive: true));

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Deactivate_is_a_soft_delete()
    {
        await Service.DeactivateAsync(Seed.Lab301);

        await using var db = NewDbContext();
        var room = await db.Rooms.FindAsync(Seed.Lab301);
        room.Should().NotBeNull();
        room!.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Update_or_deactivate_unknown_room_returns_not_found()
    {
        await FluentActions.Awaiting(() => Service.DeactivateAsync(999)).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Service.UpdateAsync(999,
                new UpdateRoomRequest("X Room", "Alpha", 10, RoomType.Lab, false, true)))
            .Should().ThrowAsync<NotFoundException>();
    }

    // ===================== Lịch phòng =====================

    [Fact]
    public async Task Schedule_lists_active_bookings_of_that_day_in_order()
    {
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(14), TestTime.Tomorrow(15), BookingStatus.Approved);
        await SeedBookingAsync(Seed.BinhId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));
        // Các lượt KHÔNG được hiện:
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(16), TestTime.Tomorrow(17), BookingStatus.Cancelled);
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(17), TestTime.Tomorrow(18), BookingStatus.Rejected);
        await SeedBookingAsync(Seed.AnId, Seed.Lab302, TestTime.Tomorrow(9), TestTime.Tomorrow(10));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Today(9), TestTime.Today(10));

        var schedule = await Service.GetScheduleAsync(Seed.Lab301, DateOnly.FromDateTime(TestTime.Tomorrow(0)));

        schedule.RoomName.Should().Be("Lab 301");
        schedule.OpeningTime.Should().Be(BookingRules.OpeningTime);
        schedule.ClosingTime.Should().Be(BookingRules.ClosingTime);
        schedule.BookedSlots.Should().Equal(
            new BookedSlotResponse(TestTime.Tomorrow(9), TestTime.Tomorrow(11), BookingStatus.Pending),
            new BookedSlotResponse(TestTime.Tomorrow(14), TestTime.Tomorrow(15), BookingStatus.Approved));
    }

    [Fact]
    public async Task Schedule_without_date_uses_today_in_campus_time()
    {
        // 23:30 UTC ngày 07/12 = 06:30 sáng 08/12 giờ Việt Nam: "hôm nay" phải là 08/12, không phải 07/12
        Time.SetUtcNow(new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero));
        await SeedBookingAsync(Seed.AnId, Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(10));

        var schedule = await Service.GetScheduleAsync(Seed.Lab301, date: null);

        schedule.Date.Should().Be(new DateOnly(2026, 12, 8));
        schedule.BookedSlots.Should().ContainSingle();
    }

    [Fact]
    public async Task Schedule_of_unknown_room_returns_not_found()
    {
        await FluentActions.Awaiting(() => Service.GetScheduleAsync(999, null)).Should().ThrowAsync<NotFoundException>();
    }
}
