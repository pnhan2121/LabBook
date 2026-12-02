using LabBook.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(LabBook.Tests.Infrastructure.PostgresFixture))]

namespace LabBook.Tests.Infrastructure;

/// <summary>
/// Một container PostgreSQL dùng chung cho toàn bộ test (bật một lần khi bắt đầu, tắt khi xong).
///
/// Vì sao test trên PostgreSQL thật thay vì EF Core InMemory: InMemory không phải database quan hệ,
/// không kiểm tra index unique, check constraint, kiểu timestamp... nên test có thể "xanh" trong khi
/// code chạy thật vẫn lỗi. Container giúp test chạy đúng loại database production đang dùng.
///
/// Cách cô lập dữ liệu giữa các test: chạy migration MỘT lần vào database mẫu (template),
/// sau đó mỗi test tạo database riêng bằng CREATE DATABASE ... TEMPLATE. PostgreSQL sao chép file
/// ở mức đĩa nên rất nhanh (vài chục ms), và mỗi test bắt đầu với đúng dữ liệu seed, không ảnh hưởng nhau,
/// chạy song song được.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TemplateDatabase = "labbook_template";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine") // cùng phiên bản với docker-compose.yml
        .WithDatabase(TemplateDatabase)
        .Build();

    // CREATE DATABASE từ cùng một template chạy đồng thời có thể bị PostgreSQL từ chối,
    // nên cho các test tạo database lần lượt từng cái
    private readonly SemaphoreSlim _createLock = new(1, 1);

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        // Chạy đúng các migration của dự án (kể cả dữ liệu seed): test luôn cả việc migration áp dụng được
        await using (var db = CreateDbContext(_container.GetConnectionString()))
        {
            await db.Database.MigrateAsync();
        }

        // Template phải không còn kết nối nào thì mới sao chép được -> đóng các kết nối Npgsql đang giữ trong pool
        NpgsqlConnection.ClearAllPools();
    }

    /// <summary>Tạo một database mới, giống hệt database mẫu, trả về connection string tới nó.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";

        await _createLock.WaitAsync();
        try
        {
            await ExecuteOnServerAsync($"CREATE DATABASE \"{name}\" TEMPLATE \"{TemplateDatabase}\"");
        }
        finally
        {
            _createLock.Release();
        }

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    /// <summary>Xóa database của một test khi test kết thúc, để container không phình ra.</summary>
    public async Task DropDatabaseAsync(string connectionString)
    {
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        using (var connection = new NpgsqlConnection(connectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        // WITH (FORCE): ngắt luôn kết nối còn sót lại (vd. của API trong integration test)
        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    public static AppDbContext CreateDbContext(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
        _createLock.Dispose();
    }

    /// <summary>Lệnh CREATE/DROP DATABASE phải chạy từ một database khác, ở đây là database "postgres" mặc định.</summary>
    private async Task ExecuteOnServerAsync(string sql)
    {
        var adminConnectionString =
            new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = "postgres", Pooling = false }
                .ConnectionString;

        await using var connection = new NpgsqlConnection(adminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
