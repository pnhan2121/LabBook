namespace LabBook.Api.Common;

/// <summary>
/// Đồng hồ nghiệp vụ: mọi quy tắc về giờ (07:00-22:00, không đặt giờ đã qua, tối đa 14 ngày)
/// đều tính theo giờ Việt Nam, bất kể server chạy ở múi giờ nào (máy dev, container UTC, cloud...).
///
/// Vì sao không gọi DateTime.Now: kết quả phụ thuộc múi giờ của máy chạy và không giả lập được.
/// Lớp này nhận TimeProvider qua DI, nên khi test (M5) chỉ cần thay bằng FakeTimeProvider
/// để "đứng" ở một thời điểm cố định.
/// </summary>
public class CampusClock(TimeProvider timeProvider)
{
    // Asia/Ho_Chi_Minh là mã IANA; .NET 6+ trên Windows tự quy đổi được nhờ ICU.
    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    /// <summary>Thời điểm hiện tại theo UTC, dùng cho cột CreatedAt (timestamptz).</summary>
    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Giờ Việt Nam hiện tại, Kind = Unspecified để so sánh trực tiếp với StartTime/EndTime
    /// (lưu dạng timestamp without time zone).
    /// </summary>
    public DateTime Now => ToCampusTime(UtcNow);

    /// <summary>
    /// Đưa một DateTime client gửi lên về giờ Việt Nam dạng Unspecified.
    /// - Không kèm múi giờ ("2026-12-03T09:00"): hiểu là giờ Việt Nam, giữ nguyên.
    /// - Có "Z" hoặc offset: đổi sang giờ Việt Nam, để "09:00+07:00" và "02:00Z" là cùng một lượt đặt.
    /// </summary>
    public static DateTime ToCampusTime(DateTime value)
    {
        var local = value.Kind switch
        {
            DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(value, TimeZone),
            DateTimeKind.Local => TimeZoneInfo.ConvertTime(value, TimeZone),
            _ => value
        };
        return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
    }
}
