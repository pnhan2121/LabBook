using System.Text.Json.Serialization;
using LabBook.Api.Common;
using LabBook.Api.Data;
using LabBook.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ============ 1. ĐĂNG KÝ SERVICE (Dependency Injection container) ============

// Controllers + trả enum dạng chữ trong JSON ("Lab" thay vì 0)
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Sinh tài liệu OpenAPI tại /openapi/v1.json
builder.Services.AddOpenApi();

// DbContext dùng PostgreSQL, connection string đọc từ appsettings
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// Scoped = mỗi HTTP request có 1 instance riêng (cùng vòng đời với DbContext)
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IBookingService, BookingService>();

// Nguồn thời gian dùng chung. Đăng ký qua DI để test có thể thay bằng FakeTimeProvider.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CampusClock>();

// Xử lý lỗi tập trung -> mọi lỗi trả về dạng ProblemDetails thống nhất
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

// ============ 2. CẤU HÌNH PIPELINE (middleware, chạy theo thứ tự) ============

// Đặt ĐẦU TIÊN để bắt được exception từ mọi middleware/controller phía sau
app.UseExceptionHandler();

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
app.UseAuthorization();
app.MapControllers();

app.Run();
