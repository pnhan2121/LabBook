using LabBook.Api.Dtos;

namespace LabBook.Tests.Infrastructure;

/// <summary>
/// Thời điểm "hiện tại" cố định cho mọi test: thứ Hai 07/12/2026, 08:00 giờ Việt Nam (01:00 UTC).
/// Cố định giờ để test không phụ thuộc lúc chạy: chạy lúc 23h hay chạy vào năm sau vẫn ra cùng kết quả.
/// </summary>
public static class TestTime
{
    public static readonly DateTimeOffset UtcNow = new(2026, 12, 7, 1, 0, 0, TimeSpan.Zero);

    /// <summary>Cùng thời điểm với UtcNow nhưng theo giờ Việt Nam, Kind = Unspecified như trong DB.</summary>
    public static readonly DateTime Now = new(2026, 12, 7, 8, 0, 0);

    public static DateTime Today(int hour, int minute = 0) => Now.Date.AddHours(hour).AddMinutes(minute);

    public static DateTime Tomorrow(int hour, int minute = 0) => Today(hour, minute).AddDays(1);

    /// <summary>Đổi "HH:mm" của ngày mai thành DateTime, dùng cho [InlineData] cho dễ đọc.</summary>
    public static DateTime Tomorrow(string time) => Tomorrow(0).Add(TimeSpan.Parse(time));
}

/// <summary>Id của dữ liệu seed trong AppDbContext.HasData. Migration chèn sẵn nên test nào cũng có.</summary>
public static class Seed
{
    public const int AdminId = 1;
    public const int AnId = 2;
    public const int BinhId = 3;

    public const string AdminEmail = "admin@labbook.dev";
    public const string AdminPassword = "Admin@123";
    public const string AnEmail = "an.nguyen@student.labbook.dev";
    public const string BinhEmail = "binh.tran@student.labbook.dev";
    public const string StudentPassword = "Student@123";

    public const int Lab301 = 1;
    public const int Lab302 = 2;
    public const int Room205 = 3;
    public const int Room410 = 4;
    public const int Meeting101 = 5;
    public const int RoomCount = 5;
}

public static class Requests
{
    public static CreateBookingRequest Booking(int roomId, DateTime start, DateTime end, string purpose = "Group study") =>
        new(roomId, start, end, purpose);
}
