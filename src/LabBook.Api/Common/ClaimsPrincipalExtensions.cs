using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LabBook.Api.Common;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Lấy id người đang gọi từ claim "sub" trong JWT. Thay cho header X-User-Id của M2:
    /// giá trị này nằm trong token đã ký nên client không tự sửa được.
    /// </summary>
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(sub, out var id)
            ? id
            : throw new UnauthorizedException("Invalid token", "The access token does not contain a valid user id.");
    }
}
