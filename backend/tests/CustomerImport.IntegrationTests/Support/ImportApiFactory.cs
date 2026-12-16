using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Xunit;

namespace CustomerImport.IntegrationTests.Support;

/// <summary>Gerçek PostgreSQL konteynerini kullanan, Docker gerektiren test sunucusu. Konteyner paylaşılır.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

public sealed class ImportApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    private readonly string _storageRoot = Path.Combine(
        Path.GetTempPath(), "customer-import-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Import:StoragePath", _storageRoot);
        builder.UseSetting("Import:MaxConcurrentJobs", "2");
        builder.UseSetting("Import:BatchSize", "2");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        try
        {
            if (disposing && Directory.Exists(_storageRoot))
            {
                Directory.Delete(_storageRoot, recursive: true);
            }
        }
        catch (IOException)
        {
            // Geçici dosyalar işletim sistemi tarafından kilitlenmişse temizlik atlanır.
        }
    }
}
