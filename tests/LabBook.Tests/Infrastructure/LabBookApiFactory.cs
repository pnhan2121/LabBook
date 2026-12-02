using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LabBook.Api.Dtos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;

namespace LabBook.Tests.Infrastructure;

/// <summary>
/// Chạy toàn bộ API trong bộ nhớ (không mở cổng mạng thật) với cùng Program.cs như production:
/// routing, model validation, JWT, [Authorize], GlobalExceptionHandler, JSON... đều là thật.
/// Chỉ thay 3 thứ: connection string (database riêng của test), JWT key, và đồng hồ (FakeTimeProvider).
/// </summary>
public sealed class LabBookApiFactory(string connectionString, FakeTimeProvider time) : WebApplicationFactory<Program>
{
    /// <summary>Cùng cách đọc/ghi JSON với API: camelCase và enum dạng chữ.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Không dùng "Development" để không tự chạy migration (database test đã clone sẵn từ template)
        // và không bật Swagger. Vì vậy phải tự truyền Jwt:Key, giống cách môi trường thật truyền Jwt__Key.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:Key", "integration-test-signing-key-at-least-32-chars");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(time);

            // Token được ký với giờ giả (vd. 07/12/2026) nhưng JwtBearer kiểm tra hạn token bằng giờ thật của máy.
            // Cho phần kiểm tra hạn dùng cùng đồng hồ giả, để test "token hết hạn" bằng cách tua giờ.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var clockSkew = options.TokenValidationParameters.ClockSkew;
                options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
                {
                    var now = time.GetUtcNow().UtcDateTime;
                    return (notBefore is null || notBefore <= now + clockSkew)
                           && (expires is null || expires > now - clockSkew);
                };
            });
        });
    }

    /// <summary>Đăng nhập qua API thật rồi trả về HttpClient đã gắn sẵn header Authorization: Bearer.</summary>
    public async Task<HttpClient> CreateClientAsAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
