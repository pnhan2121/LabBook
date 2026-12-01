using LabBook.Api.Entities;

namespace LabBook.Api.Services;

/// <summary>
/// Gom các con số của quy tắc nghiệp vụ về một chỗ.
/// Muốn đổi giờ mở cửa hay giới hạn lượt đặt thì chỉ sửa ở đây, và test (M5) dùng lại được đúng các hằng số này.
/// </summary>
public static class BookingRules
{
    // BR-02: thời lượng mỗi lượt đặt
    public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);

    // BR-03: khung giờ được phép và giới hạn đặt trước
    public static readonly TimeOnly OpeningTime = new(7, 0);
    public static readonly TimeOnly ClosingTime = new(22, 0);
    public const int MaxDaysInAdvance = 14;

    // BR-04: số lượt đặt sắp tới tối đa của một Student
    public const int MaxUpcomingBookingsPerStudent = 3;

    /// <summary>
    /// Các trạng thái đang "giữ chỗ": dùng cho BR-01 (trùng lịch) và BR-04 (giới hạn lượt).
    /// Lượt đã Rejected/Cancelled coi như không tồn tại.
    /// </summary>
    public static readonly BookingStatus[] ActiveStatuses = [BookingStatus.Pending, BookingStatus.Approved];
}
