namespace LabBook.Api.Entities;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Mật khẩu đã băm (BCrypt, làm ở M3). Không bao giờ đưa vào DTO trả ra ngoài.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Student;

    /// <summary>Lưu UTC (timestamptz) vì đây là "thời điểm xảy ra", không phải giờ nghiệp vụ.</summary>
    public DateTime CreatedAt { get; set; }

    public ICollection<Booking> Bookings { get; set; } = [];
}
