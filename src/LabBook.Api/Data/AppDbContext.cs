using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Api.Data;

/// <summary>
/// DbContext = "cửa ngõ" vào database. Mỗi DbSet tương ứng một bảng.
/// Ta viết LINQ trên DbSet, EF Core dịch thành SQL và gửi tới PostgreSQL.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Booking> Bookings => Set<Booking>();

    /// <summary>
    /// Exclusion constraint chặn trùng lịch (BR-01) ở tầng database. Tạo bằng SQL thô trong migration
    /// AddBookingOverlapConstraint vì EF Core không có API cho loại constraint này.
    /// BookingService dựa vào tên này để đổi lỗi vi phạm thành 409.
    /// </summary>
    public const string BookingOverlapConstraint = "EX_Bookings_NoOverlap";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // btree_gist cho phép index GiST so sánh "=" trên cột số (RoomId),
        // cần cho exclusion constraint kết hợp RoomId với khoảng thời gian (xem BookingOverlapConstraint)
        modelBuilder.HasPostgresExtension("btree_gist");

        // Fluent API: cấu hình chi tiết cho bảng Rooms
        modelBuilder.Entity<Room>(room =>
        {
            room.Property(r => r.Name).HasMaxLength(50).IsRequired();
            room.Property(r => r.Building).HasMaxLength(50).IsRequired();

            // Lưu enum dưới dạng chữ ("Lab") thay vì số (0) -> đọc DB dễ hiểu hơn
            room.Property(r => r.Type).HasConversion<string>().HasMaxLength(20);

            // Không cho 2 phòng trùng tên (ràng buộc ở mức database)
            room.HasIndex(r => r.Name).IsUnique();

            // Dữ liệu mẫu: được chèn vào DB khi chạy migration
            room.HasData(
                new Room { Id = 1, Name = "Lab 301", Building = "Alpha", Capacity = 40, Type = RoomType.Lab, HasProjector = true },
                new Room { Id = 2, Name = "Lab 302", Building = "Alpha", Capacity = 35, Type = RoomType.Lab, HasProjector = false },
                new Room { Id = 3, Name = "Room 205", Building = "Beta", Capacity = 30, Type = RoomType.Classroom, HasProjector = true },
                new Room { Id = 4, Name = "Room 410", Building = "Gamma", Capacity = 60, Type = RoomType.Classroom, HasProjector = true },
                new Room { Id = 5, Name = "Meeting 101", Building = "Delta", Capacity = 10, Type = RoomType.MeetingRoom, HasProjector = false }
            );
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.FullName).HasMaxLength(100).IsRequired();
            user.Property(u => u.Email).HasMaxLength(100).IsRequired();
            user.Property(u => u.PasswordHash).IsRequired();
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            user.Property(u => u.CreatedAt).HasColumnType("timestamp with time zone");

            user.HasIndex(u => u.Email).IsUnique();

            // Người dùng mẫu cho môi trường dev. Mật khẩu: admin là "Admin@123", hai sinh viên là "Student@123".
            // Hash BCrypt được tạo sẵn một lần rồi ghi cố định: BCrypt sinh salt ngẫu nhiên, nếu gọi
            // HashPassword ở đây thì mỗi lần tạo migration EF Core thấy seed "thay đổi" và sinh lệnh UPDATE thừa.
            // CreatedAt cố định cũng vì lý do đó.
            var seededAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            const string adminHash = "$2a$11$MDIFk6OaYdt.UGeR.H6lROvrwGm8s7aka1irsXwAnRFkMJN0KDD42";
            const string studentHash = "$2a$11$oOGGlwIWD.84mnRDghRaS.FRVscGZVw2Y43yb7xiwW/emfWE637/.";
            user.HasData(
                new User { Id = 1, FullName = "LabBook Admin", Email = "admin@labbook.dev", PasswordHash = adminHash, Role = UserRole.Admin, CreatedAt = seededAt },
                new User { Id = 2, FullName = "Nguyen Van An", Email = "an.nguyen@student.labbook.dev", PasswordHash = studentHash, Role = UserRole.Student, CreatedAt = seededAt },
                new User { Id = 3, FullName = "Tran Thi Binh", Email = "binh.tran@student.labbook.dev", PasswordHash = studentHash, Role = UserRole.Student, CreatedAt = seededAt }
            );
        });

        modelBuilder.Entity<Booking>(booking =>
        {
            // Giờ đặt phòng là giờ Việt Nam "trên đồng hồ", không gắn múi giờ (xem CampusClock)
            booking.Property(b => b.StartTime).HasColumnType("timestamp without time zone");
            booking.Property(b => b.EndTime).HasColumnType("timestamp without time zone");
            booking.Property(b => b.CreatedAt).HasColumnType("timestamp with time zone");

            booking.Property(b => b.Purpose).HasMaxLength(200).IsRequired();
            booking.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);

            // Restrict: không cho xóa cứng phòng/user khi còn lượt đặt, tránh mất lịch sử.
            // (Phòng vốn chỉ bị ẩn bằng IsActive nên bình thường không chạm tới trường hợp này.)
            booking.HasOne(b => b.Room).WithMany(r => r.Bookings)
                .HasForeignKey(b => b.RoomId).OnDelete(DeleteBehavior.Restrict);
            booking.HasOne(b => b.User).WithMany(u => u.Bookings)
                .HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);

            // Hai truy vấn chạy nhiều nhất: kiểm tra trùng lịch theo phòng (BR-01)
            // và đếm lượt đặt sắp tới của một user (BR-04)
            booking.HasIndex(b => new { b.RoomId, b.StartTime });
            booking.HasIndex(b => new { b.UserId, b.StartTime });

            // Lưới an toàn ở tầng DB cho BR-02: kể cả có ai ghi thẳng vào DB cũng không lưu được lượt đặt "ngược giờ"
            booking.ToTable(t => t.HasCheckConstraint("CK_Bookings_EndAfterStart", "\"EndTime\" > \"StartTime\""));
        });
    }
}
