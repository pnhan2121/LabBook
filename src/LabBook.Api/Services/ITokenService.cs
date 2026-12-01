using LabBook.Api.Entities;

namespace LabBook.Api.Services;

public record AccessToken(string Token, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken CreateToken(User user);
}
