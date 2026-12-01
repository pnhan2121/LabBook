using System.ComponentModel.DataAnnotations;
using LabBook.Api.Common;
using LabBook.Api.Entities;

namespace LabBook.Api.Dtos;

/// <summary>
/// Mật khẩu tối đa 72 ký tự vì BCrypt chỉ dùng 72 byte đầu; phần dư bị bỏ qua âm thầm,
/// chặn từ đầu để người dùng không tưởng mật khẩu dài của mình an toàn hơn thực tế.
/// </summary>
public record RegisterRequest(
    [Required, TrimmedStringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(100)] string Email,
    [Required, StringLength(72, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

/// <summary>Thông tin user trả ra ngoài. Không bao giờ có PasswordHash.</summary>
public record UserResponse(int Id, string FullName, string Email, UserRole Role, DateTime CreatedAt);

public record AuthResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);

public static class UserMappings
{
    public static UserResponse ToResponse(this User u) => new(u.Id, u.FullName, u.Email, u.Role, u.CreatedAt);
}
