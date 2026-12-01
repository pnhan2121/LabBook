using System.Text;
using LabBook.Api.Common;
using LabBook.Api.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LabBook.Api.Services;

/// <summary>
/// Tạo JWT sau khi đăng nhập/đăng ký thành công.
/// Token chứa sẵn id, email, tên và vai trò nên mỗi request không cần tra DB chỉ để biết "ai đang gọi, có quyền gì".
/// Đổi lại: nếu admin đổi vai trò của user thì token cũ vẫn mang vai trò cũ tới khi hết hạn,
/// nên thời hạn token để ngắn (mặc định 60 phút).
/// </summary>
public class TokenService(IOptions<JwtOptions> options, CampusClock clock) : ITokenService
{
    private readonly JwtOptions _jwt = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateToken(User user)
    {
        var now = clock.UtcNow;
        var expiresAt = now.AddMinutes(_jwt.ExpiresMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            // Dùng tên claim ngắn chuẩn JWT ("sub", "role"...) thay vì URI dài của .NET,
            // Program.cs tắt MapInboundClaims để đọc lại đúng các tên này
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Email] = user.Email,
                [JwtRegisteredClaimNames.Name] = user.FullName,
                ["role"] = user.Role.ToString()
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)), SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(_handler.CreateToken(descriptor), expiresAt);
    }
}
