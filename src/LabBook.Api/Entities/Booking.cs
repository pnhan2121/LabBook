namespace LabBook.Api.Entities;

public class Booking
{
    public int Id { get; set; }

    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>
    /// Giờ bắt đầu/kết thúc theo giờ Việt Nam, lưu "timestamp without time zone".
    /// Vì sao không lưu UTC: quy tắc 07:00-22:00 là giờ trên đồng hồ ở trường,
    /// lưu đúng giờ địa phương thì truy vấn theo ngày/giờ đơn giản và đọc DB dễ hiểu.
    /// </summary>
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    public string Purpose { get; set; } = string.Empty;
    public BookingStatus Status { get; set; } = BookingStatus.Pending;

    /// <summary>Thời điểm tạo, lưu UTC (timestamptz).</summary>
    public DateTime CreatedAt { get; set; }
}
