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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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
    }
}
