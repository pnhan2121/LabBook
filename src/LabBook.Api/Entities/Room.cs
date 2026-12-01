namespace LabBook.Api.Entities;

/// <summary>
/// Entity = class ánh xạ 1-1 với một bảng trong database (bảng "Rooms").
/// Mỗi property là một cột. EF Core tự hiểu "Id" là khóa chính.
/// </summary>
public class Room
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Building { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public RoomType Type { get; set; }
    public bool HasProjector { get; set; }

    /// <summary>Soft delete: phòng bị "xóa" chỉ chuyển IsActive = false, dữ liệu vẫn còn.</summary>
    public bool IsActive { get; set; } = true;

    public ICollection<Booking> Bookings { get; set; } = [];
}
