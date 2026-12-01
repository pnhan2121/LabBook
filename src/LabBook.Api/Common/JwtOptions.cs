using System.ComponentModel.DataAnnotations;

namespace LabBook.Api.Common;

/// <summary>
/// Cấu hình JWT, đọc từ section "Jwt" trong appsettings.
/// Kiểm tra ngay lúc khởi động (ValidateOnStart): thiếu Key hoặc Key quá ngắn thì app dừng luôn,
/// thay vì chạy lên rồi mới lỗi ở request đăng nhập đầu tiên.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; init; } = string.Empty;
    [Required] public string Audience { get; init; } = string.Empty;

    /// <summary>
    /// Khóa ký HMAC-SHA256, tối thiểu 32 ký tự (256 bit).
    /// Chỉ môi trường dev mới có sẵn trong appsettings.Development.json;
    /// môi trường thật phải truyền qua biến môi trường Jwt__Key hoặc user-secrets.
    /// </summary>
    [Required, MinLength(32)] public string Key { get; init; } = string.Empty;

    [Range(5, 1440)] public int ExpiresMinutes { get; init; } = 60;
}
