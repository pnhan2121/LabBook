using Microsoft.Extensions.Time.Testing;

namespace LabBook.Tests.Infrastructure;

/// <summary>Lớp cha cho integration test: mỗi test có database riêng và một bản API riêng chạy trên database đó.</summary>
public abstract class ApiTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = string.Empty;

    protected FakeTimeProvider Time { get; } = new(TestTime.UtcNow);

    protected LabBookApiFactory Api { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _connectionString = await postgres.CreateDatabaseAsync();
        Api = new LabBookApiFactory(_connectionString, Time);
    }

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        await postgres.DropDatabaseAsync(_connectionString);
        GC.SuppressFinalize(this);
    }

    protected Task<HttpClient> LoginAsAdminAsync() => Api.CreateClientAsAsync(Seed.AdminEmail, Seed.AdminPassword);
    protected Task<HttpClient> LoginAsAnAsync() => Api.CreateClientAsAsync(Seed.AnEmail, Seed.StudentPassword);
    protected Task<HttpClient> LoginAsBinhAsync() => Api.CreateClientAsAsync(Seed.BinhEmail, Seed.StudentPassword);
}
