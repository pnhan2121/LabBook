using Microsoft.Extensions.Time.Testing;

namespace LabBook.Tests.Infrastructure;

/// <summary>Lớp cha cho integration test: mỗi test có database riêng và một bản API riêng chạy trên database đó.</summary>
public abstract class ApiTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    /// <summary>Database riêng của test, để đọc lại trực tiếp kết quả API đã ghi.</summary>
    protected string ConnectionString { get; private set; } = string.Empty;

    protected FakeTimeProvider Time { get; } = new(TestTime.UtcNow);

    protected LabBookApiFactory Api { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        ConnectionString = await postgres.CreateDatabaseAsync();
        Api = new LabBookApiFactory(ConnectionString, Time);
    }

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        await postgres.DropDatabaseAsync(ConnectionString);
        GC.SuppressFinalize(this);
    }

    protected Task<HttpClient> LoginAsAdminAsync() => Api.CreateClientAsAsync(Seed.AdminEmail, Seed.AdminPassword);
    protected Task<HttpClient> LoginAsAnAsync() => Api.CreateClientAsAsync(Seed.AnEmail, Seed.StudentPassword);
    protected Task<HttpClient> LoginAsBinhAsync() => Api.CreateClientAsAsync(Seed.BinhEmail, Seed.StudentPassword);
}
