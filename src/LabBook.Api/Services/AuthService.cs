using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabBook.Api.Services;

public class AuthService(AppDbContext db, ITokenService tokenService, CampusClock clock) : IAuthService
{
    // Hash của một chuỗi bất kỳ, chỉ dùng để "băm cho có" khi email không tồn tại (xem LoginAsync)
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("labbook-dummy-password");

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);

        // Kiểm tra trước để trả 409 rõ ràng; index unique trên Email vẫn là chốt chặn cuối ở tầng DB
        if (await db.Users.AnyAsync(u => u.Email == email))
        {
            throw new ConflictException("Email already registered", $"An account with email '{email}' already exists.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            // BCrypt tự sinh salt ngẫu nhiên và nhúng vào chuỗi hash, nên không cần cột salt riêng
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            // Đăng ký công khai luôn là Student; Admin chỉ được tạo bằng seed/thao tác nội bộ
            Role = UserRole.Student,
            CreatedAt = clock.UtcNow
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        return CreateAuthResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email);

        // Email không tồn tại vẫn chạy Verify với hash giả: BCrypt cố tình chậm (~100ms),
        // nếu bỏ qua bước này thì kẻ tấn công đo thời gian phản hồi là đoán được email nào đã đăng ký
        var passwordOk = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);

        // Cùng một thông báo cho "sai email" và "sai mật khẩu", cũng để không lộ email nào tồn tại
        if (user is null || !passwordOk)
        {
            throw new UnauthorizedException("Invalid credentials", "Invalid email or password.");
        }

        return CreateAuthResponse(user);
    }

    public async Task<UserResponse> GetCurrentUserAsync(int userId)
    {
        // Token còn hạn nhưng user đã bị xóa khỏi DB -> coi như chưa đăng nhập
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new UnauthorizedException("Unknown user", "The user for this token no longer exists.");
        return user.ToResponse();
    }

    private AuthResponse CreateAuthResponse(User user)
    {
        var token = tokenService.CreateToken(user);
        return new AuthResponse(token.Token, token.ExpiresAt, user.ToResponse());
    }

    /// <summary>"An@Mail.com " và "an@mail.com" là cùng một tài khoản.</summary>
    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
