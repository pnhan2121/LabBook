using System.Net;
using System.Net.Http.Json;
using LabBook.Api.Entities;
using LabBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Tests.Integration;

/// <summary>
/// Race condition của BR-01: service kiểm tra trùng lịch rồi mới INSERT. Nếu nhiều request cùng tới,
/// tất cả có thể cùng qua bước kiểm tra (lúc đó chưa ai INSERT) và cùng được lưu.
/// Chốt chặn là exclusion constraint trong PostgreSQL; test này bắn nhiều request cùng lúc để chứng minh
/// chỉ đúng một request thắng.
/// </summary>
public class ConcurrentBookingTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    private const int ParallelRequests = 10;

    [Fact]
    public async Task Simultaneous_requests_for_the_same_slot_create_exactly_one_booking()
    {
        // Dùng Admin vì Admin không bị giới hạn 3 lượt (BR-04), để chỉ còn BR-01 quyết định kết quả
        var admin = await LoginAsAdminAsync();
        var request = Requests.Booking(Seed.Lab301, TestTime.Tomorrow(9), TestTime.Tomorrow(11));

        // Barrier giữ tất cả task lại rồi thả cùng lúc, để các request thực sự chồng lên nhau
        using var barrier = new Barrier(ParallelRequests);
        var responses = await Task.WhenAll(Enumerable.Range(0, ParallelRequests).Select(_ => Task.Run(async () =>
        {
            barrier.SignalAndWait(TestContext.Current.CancellationToken);
            return await admin.PostAsJsonAsync("/api/bookings", request, LabBookApiFactory.Json);
        })));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);

        // Mọi request thua đều nhận 409 dạng ProblemDetails như khi trùng lịch bình thường, không phải 500
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            var problem = await lost.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            problem.Title.Should().Be("Booking conflict");
        }

        await using var db = PostgresFixture.CreateDbContext(ConnectionString);
        (await db.Bookings.CountAsync(b => b.Status == BookingStatus.Pending)).Should().Be(1);
    }

    [Fact]
    public async Task Simultaneous_requests_from_one_student_respect_the_limit_of_3()
    {
        // BR-04 cũng "đếm rồi mới INSERT": 10 request cùng lúc đều có thể đếm thấy 0 lượt và cùng qua.
        // Mỗi request một khung giờ khác nhau (không trùng lịch) để chỉ còn BR-04 quyết định kết quả.
        // Rải ra cả 5 phòng: nếu dồn vào một phòng thì khóa theo phòng đã tự xếp hàng mọi request,
        // test sẽ pass kể cả khi thiếu khóa theo sinh viên.
        var an = await LoginAsAnAsync();

        using var barrier = new Barrier(ParallelRequests);
        var responses = await Task.WhenAll(Enumerable.Range(0, ParallelRequests).Select(i => Task.Run(async () =>
        {
            var roomId = 1 + i % Seed.RoomCount;
            var hour = 9 + i / Seed.RoomCount;
            var request = Requests.Booking(roomId, TestTime.Tomorrow(hour), TestTime.Tomorrow(hour + 1));
            barrier.SignalAndWait(TestContext.Current.CancellationToken);
            return await an.PostAsJsonAsync("/api/bookings", request, LabBookApiFactory.Json);
        })));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(3);
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            var problem = await lost.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            problem.Title.Should().Be("Booking limit reached");
        }
    }
}
