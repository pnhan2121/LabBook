using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace LabBook.Tests.Infrastructure;

/// <summary>
/// Lớp cha cho test tầng Service: mỗi test có database riêng (clone từ template) và đồng hồ giả riêng.
///
/// Test ở tầng này gọi thẳng service (không qua HTTP), nên nhanh và chỉ ra chính xác quy tắc nào sai.
/// Phần HTTP (status code, JSON, phân quyền theo token) được kiểm tra ở Integration/.
/// </summary>
public abstract class DatabaseTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = string.Empty;

    /// <summary>Đồng hồ giả, mặc định đứng ở TestTime.UtcNow. Test có thể tua: Time.SetUtcNow(...)/Advance(...).</summary>
    protected FakeTimeProvider Time { get; } = new(TestTime.UtcNow);

    protected CampusClock Clock => new(Time);

    /// <summary>DbContext truyền vào service đang được test.</summary>
    protected AppDbContext Db { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _connectionString = await postgres.CreateDatabaseAsync();
        Db = PostgresFixture.CreateDbContext(_connectionString);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await postgres.DropDatabaseAsync(_connectionString);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// DbContext MỚI để đọc lại kết quả. Không dùng Db vì Db còn giữ entity trong bộ nhớ (change tracker):
    /// đọc qua Db có thể thấy giá trị đã gán nhưng chưa thực sự lưu xuống database.
    /// </summary>
    protected AppDbContext NewDbContext() => PostgresFixture.CreateDbContext(_connectionString);

    /// <summary>
    /// Gỡ exclusion constraint chặn trùng lịch, CHỈ trên database riêng của test đang chạy.
    /// Dùng để kiểm tra các lớp bảo vệ trong code (vd. BR-08) với dữ liệu mà constraint bình thường không cho tạo.
    /// </summary>
    protected async Task DropOverlapConstraintAsync()
    {
        await using var db = NewDbContext();
        await db.Database.ExecuteSqlRawAsync(
            $"""ALTER TABLE "Bookings" DROP CONSTRAINT "{AppDbContext.BookingOverlapConstraint}" """);
    }

    /// <summary>
    /// Ghi thẳng một lượt đặt vào DB, bỏ qua các quy tắc trong service (nhưng vẫn chịu constraint của DB).
    /// Dùng để dựng tình huống mà API bình thường không tạo ra được (lượt trong quá khứ, lượt đã Rejected...).
    /// </summary>
    protected async Task<Booking> SeedBookingAsync(int userId, int roomId, DateTime start, DateTime end,
        BookingStatus status = BookingStatus.Pending)
    {
        var booking = new Booking
        {
            UserId = userId,
            RoomId = roomId,
            StartTime = start,
            EndTime = end,
            Purpose = "Seeded booking",
            Status = status,
            CreatedAt = TestTime.UtcNow.UtcDateTime
        };

        await using var db = NewDbContext();
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }
}
