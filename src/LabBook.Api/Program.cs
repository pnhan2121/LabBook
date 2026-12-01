using System.Text;
using System.Text.Json.Serialization;
using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ============ 1. ĐĂNG KÝ SERVICE (Dependency Injection container) ============

// Controllers + enum dạng chữ trong JSON ("Lab" thay vì 0).
// allowIntegerValues: false -> client gửi "type": 0 hay 99 sẽ nhận 400, buộc dùng đúng tên enum;
// nếu cho phép số, 99 sẽ lọt vào thành một giá trị enum không tồn tại.
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

// Sinh tài liệu OpenAPI tại /openapi/v1.json, kèm khai báo Bearer để Swagger UI có nút "Authorize"
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

// DbContext dùng PostgreSQL, connection string đọc từ appsettings
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// Scoped = mỗi HTTP request có 1 instance riêng (cùng vòng đời với DbContext)
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();

// Nguồn thời gian dùng chung. Đăng ký qua DI để test có thể thay bằng FakeTimeProvider.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CampusClock>();

// ---- Xác thực bằng JWT ----
// Đọc section "Jwt" và kiểm tra ngay khi khởi động: thiếu Key thì app dừng với thông báo rõ ràng
builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

// Cấu hình JwtBearer qua IOptions<JwtOptions> để dùng chung đúng một nguồn cấu hình với TokenService
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;

        // Giữ nguyên tên claim ngắn ("sub", "role") thay vì đổi sang URI dài kiểu
        // "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"
        bearer.MapInboundClaims = false;

        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            // Mặc định cho lệch đồng hồ 5 phút, quá rộng với token 60 phút
            ClockSkew = TimeSpan.FromSeconds(30),
            // Cho [Authorize(Roles = "Admin")] và User.Identity.Name đọc đúng claim
            RoleClaimType = "role",
            NameClaimType = JwtRegisteredClaimNames.Name
        };
    });

builder.Services.AddAuthorization();

// Xử lý lỗi tập trung -> mọi lỗi trả về dạng ProblemDetails thống nhất
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

// ============ 2. CẤU HÌNH PIPELINE (middleware, chạy theo thứ tự) ============

// Đặt ĐẦU TIÊN để bắt được exception từ mọi middleware/controller phía sau
app.UseExceptionHandler();

// 401/403 do middleware xác thực trả về vốn có body rỗng; dòng này điền body ProblemDetails
// để client nhận cùng một định dạng lỗi như các lỗi khác
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Swagger UI tại /swagger, đọc tài liệu từ /openapi/v1.json
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "LabBook API v1"));

    // Môi trường dev: tự áp dụng migration khi khởi động -> không cần gõ "dotnet ef database update"
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.UseHttpsRedirection();

// Thứ tự bắt buộc: xác thực (bạn là ai) trước, phân quyền (bạn được làm gì) sau
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
