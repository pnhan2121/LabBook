using System.Net;
using System.Net.Http.Json;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Tests.Infrastructure;

namespace LabBook.Tests.Integration;

/// <summary>
/// Integration test: gửi HTTP request thật qua toàn bộ pipeline (routing, JWT, [Authorize], validation,
/// service, PostgreSQL, GlobalExceptionHandler). Không lặp lại từng trường hợp của BR (đã có ở Services/),
/// mà kiểm tra các tầng ghép với nhau đúng: đúng mã HTTP, đúng định dạng lỗi, đúng phân quyền.
/// </summary>
public class BookingFlowTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task Student_books_admin_approves_and_schedule_shows_the_slot()
    {
        var an = await LoginAsAnAsync();
        var admin = await LoginAsAdminAsync();
        var anonymous = Api.CreateClient();

        // 1. Sinh viên đặt phòng -> 201, trạng thái Pending
        var create = await an.PostAsJsonAsync("/api/bookings",
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)), LabBookApiFactory.Json);
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        create.Headers.Location!.OriginalString.Should().Be("/api/bookings/my");
        var booking = await create.Content.ReadFromJsonAsync<BookingResponse>(LabBookApiFactory.Json);
        booking!.Status.Should().Be(BookingStatus.Pending);

        // 2. Admin duyệt -> 200, Approved
        var approve = await admin.PatchAsync($"/api/bookings/{booking.Id}/approve", null);
        approve.StatusCode.Should().Be(HttpStatusCode.OK);
        (await approve.Content.ReadFromJsonAsync<BookingResponse>(LabBookApiFactory.Json))!
            .Status.Should().Be(BookingStatus.Approved);

        // 3. Lịch phòng (public, không cần đăng nhập) hiện khung giờ đó
        var schedule = await anonymous.GetFromJsonAsync<RoomScheduleResponse>(
            $"/api/rooms/{Seed.Lab301}/schedule?date=2026-12-08", LabBookApiFactory.Json);
        schedule!.BookedSlots.Should().ContainSingle()
            .Which.Should().Be(new BookedSlotResponse(TestTime.Tomorrow(9), TestTime.Tomorrow(11), BookingStatus.Approved));

        // 4. Lượt đặt xuất hiện trong "của tôi"
        var mine = await an.GetFromJsonAsync<List<BookingResponse>>("/api/bookings/my", LabBookApiFactory.Json);
        mine!.Should().ContainSingle().Which.Id.Should().Be(booking.Id);
    }

    [Fact]
    public async Task Overlapping_booking_returns_409_problem_details()
    {
        var an = await LoginAsAnAsync();
        var binh = await LoginAsBinhAsync();
        (await an.PostAsJsonAsync("/api/bookings",
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)), LabBookApiFactory.Json))
            .EnsureSuccessStatusCode();

        var response = await binh.PostAsJsonAsync("/api/bookings",
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(10), TestTime.Tomorrow(12)), LabBookApiFactory.Json);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        problem.Title.Should().Be("Booking conflict");
        problem.Detail.Should().Be("Lab 301 is already booked from 09:00 to 11:00 on 2026-12-08.");
    }

    [Fact]
    public async Task Business_rule_violation_returns_400_problem_details()
    {
        var an = await LoginAsAnAsync();

        var response = await an.PostAsJsonAsync("/api/bookings",
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(6), TestTime.Tomorrow(8)), LabBookApiFactory.Json);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        problem.Title.Should().Be("Outside opening hours");
    }

    [Fact]
    public async Task Time_with_utc_offset_is_stored_as_campus_time()
    {
        var an = await LoginAsAnAsync();

        // Gửi JSON thô để chắc chắn đúng chuỗi client gửi lên: 02:00Z = 09:00 giờ Việt Nam
        var response = await an.PostAsync("/api/bookings", JsonContent.Create(new
        {
            roomId = Seed.Lab301,
            startTime = "2026-12-08T02:00:00Z",
            endTime = "2026-12-08T11:00:00+07:00",
            purpose = "Group study"
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var booking = await response.Content.ReadFromJsonAsync<BookingResponse>(LabBookApiFactory.Json);
        booking!.StartTime.Should().Be(TestTime.Tomorrow(9));
        booking.EndTime.Should().Be(TestTime.Tomorrow(11));
    }

    [Fact]
    public async Task Invalid_body_returns_400_with_field_errors()
    {
        var an = await LoginAsAnAsync();

        var response = await an.PostAsync("/api/bookings", JsonContent.Create(new
        {
            roomId = 0,
            startTime = "2026-12-08T09:00:00",
            purpose = "  a  " // sau khi trim chỉ còn 1 ký tự
        }));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = problem.Extensions["errors"]!.ToString();
        errors.Should().Contain("RoomId").And.Contain("EndTime").And.Contain("Purpose");
    }

    [Theory]
    [InlineData("/api/bookings?status=99")]
    [InlineData("/api/rooms?type=99")]
    [InlineData("/api/bookings?status=Unknown")]
    public async Task Undefined_enum_value_in_query_string_is_rejected(string url)
    {
        // Query string không đi qua JsonStringEnumConverter; model binder của ASP.NET Core tự chặn
        // giá trị không có trong enum. Test này giữ cho hành vi đó không bị mất khi đổi cấu hình
        var admin = await LoginAsAdminAsync();

        var response = await admin.GetAsync(url);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
    }

    // ===================== Xác thực và phân quyền =====================

    [Theory]
    [InlineData("GET", "/api/bookings/my")]
    [InlineData("POST", "/api/bookings")]
    [InlineData("PATCH", "/api/bookings/1/cancel")]
    [InlineData("POST", "/api/rooms")]
    [InlineData("GET", "/api/auth/me")]
    public async Task Endpoints_requiring_login_return_401_without_token(string method, string url)
    {
        var anonymous = Api.CreateClient();

        var response = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/bookings")]
    [InlineData("PATCH", "/api/bookings/1/approve")]
    [InlineData("PATCH", "/api/bookings/1/reject")]
    [InlineData("DELETE", "/api/rooms/1")]
    public async Task Admin_only_endpoints_return_403_for_students(string method, string url)
    {
        var an = await LoginAsAnAsync();

        var response = await an.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Student_cannot_cancel_someone_elses_booking()
    {
        var an = await LoginAsAnAsync();
        var binh = await LoginAsBinhAsync();
        var create = await an.PostAsJsonAsync("/api/bookings",
            Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11)), LabBookApiFactory.Json);
        var booking = await create.Content.ReadFromJsonAsync<BookingResponse>(LabBookApiFactory.Json);

        var response = await binh.PatchAsync($"/api/bookings/{booking!.Id}/cancel", null);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        (await an.PatchAsync($"/api/bookings/{booking.Id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Expired_token_returns_401()
    {
        var an = await LoginAsAnAsync();
        (await an.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Token sống 60 phút, cho phép lệch đồng hồ 30 giây
        Time.Advance(TimeSpan.FromMinutes(61));

        (await an.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Tampered_token_returns_401()
    {
        var an = await LoginAsAnAsync();
        var token = an.DefaultRequestHeaders.Authorization!.Parameter!;
        an.DefaultRequestHeaders.Authorization = new("Bearer", token[..^4] + "AAAA"); // sửa chữ ký

        (await an.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
