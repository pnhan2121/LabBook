using LabBook.Api.Common;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using LabBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LabBook.Tests.Services;

public class AuthServiceTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private static readonly JwtOptions Jwt = new()
    {
        Issuer = "LabBook",
        Audience = "LabBook",
        Key = "test-signing-key-at-least-32-characters-long",
        ExpiresMinutes = 60
    };

    private AuthService Service => new(Db, new TokenService(Options.Create(Jwt), Clock), Clock);

    [Fact]
    public async Task Register_creates_student_with_normalized_email_and_hashed_password()
    {
        var result = await Service.RegisterAsync(new RegisterRequest("  Le Van Cuong ", "  Cuong.Le@Mail.COM ", "Password@1"));

        result.User.FullName.Should().Be("Le Van Cuong");
        result.User.Email.Should().Be("cuong.le@mail.com");
        result.User.Role.Should().Be(UserRole.Student); // đăng ký công khai không bao giờ ra Admin
        result.AccessToken.Should().NotBeNullOrEmpty();

        await using var db = NewDbContext();
        var saved = await db.Users.SingleAsync(u => u.Email == "cuong.le@mail.com");
        saved.PasswordHash.Should().NotBe("Password@1");
        BCrypt.Net.BCrypt.Verify("Password@1", saved.PasswordHash).Should().BeTrue();
        saved.CreatedAt.Should().Be(TestTime.UtcNow.UtcDateTime);
    }

    [Fact]
    public async Task Register_with_existing_email_in_any_case_is_a_conflict()
    {
        var act = () => Service.RegisterAsync(new RegisterRequest("Someone", "AN.NGUYEN@student.labbook.dev", "Password@1"));

        await act.Should().ThrowAsync<ConflictException>().Where(e => e.Title == "Email already registered");
    }

    [Fact]
    public async Task Login_returns_token_with_user_claims()
    {
        var result = await Service.LoginAsync(new LoginRequest(" Admin@LabBook.dev ", Seed.AdminPassword));

        result.User.Id.Should().Be(Seed.AdminId);
        result.ExpiresAt.Should().Be(TestTime.UtcNow.UtcDateTime.AddMinutes(60));

        var token = new JsonWebTokenHandler().ReadJsonWebToken(result.AccessToken);
        token.Subject.Should().Be(Seed.AdminId.ToString());
        token.GetClaim("role").Value.Should().Be("Admin");
        token.Issuer.Should().Be("LabBook");
        token.ValidTo.Should().Be(TestTime.UtcNow.UtcDateTime.AddMinutes(60));
    }

    [Fact]
    public async Task Login_with_wrong_password_or_unknown_email_gives_the_same_error()
    {
        var wrongPassword = () => Service.LoginAsync(new LoginRequest(Seed.AnEmail, "Wrong@123"));
        var unknownEmail = () => Service.LoginAsync(new LoginRequest("nobody@labbook.dev", Seed.StudentPassword));

        // Cùng thông báo để không lộ email nào đã đăng ký
        await wrongPassword.Should().ThrowAsync<UnauthorizedException>().WithMessage("Invalid email or password.");
        await unknownEmail.Should().ThrowAsync<UnauthorizedException>().WithMessage("Invalid email or password.");
    }

    [Fact]
    public async Task Registered_user_can_log_in()
    {
        await Service.RegisterAsync(new RegisterRequest("Le Van Cuong", "cuong@mail.com", "Password@1"));

        var result = await Service.LoginAsync(new LoginRequest("CUONG@mail.com", "Password@1"));

        result.User.Email.Should().Be("cuong@mail.com");
    }

    [Fact]
    public async Task Current_user_is_returned_without_password_hash()
    {
        var me = await Service.GetCurrentUserAsync(Seed.BinhId);

        me.Should().BeEquivalentTo(new { Id = Seed.BinhId, FullName = "Tran Thi Binh", Email = Seed.BinhEmail, Role = UserRole.Student });
        typeof(UserResponse).GetProperties().Select(p => p.Name).Should().NotContain("PasswordHash");
    }

    [Fact]
    public async Task Current_user_that_no_longer_exists_is_unauthorized()
    {
        await FluentActions.Awaiting(() => Service.GetCurrentUserAsync(999)).Should().ThrowAsync<UnauthorizedException>();
    }
}
