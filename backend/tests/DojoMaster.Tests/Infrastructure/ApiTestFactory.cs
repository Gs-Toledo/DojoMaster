using DojoMaster.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DojoMaster.Tests.Infrastructure;

public sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;
    private readonly string _storageBasePath;

    public ApiTestFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _storageBasePath = Path.Combine(Path.GetTempPath(), $"dojomaster-test-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_storageBasePath);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Storage:LocalBasePath", _storageBasePath);
        builder.UseSetting("RateLimiting:Enabled", "false");
        builder.UseSetting("Asaas:ApiKey", "");
        builder.UseSetting("Asaas:WebhookAccessToken", "dev-asaas-webhook-token");
        builder.UseSetting("WhatsApp:AccessToken", "");
        builder.UseSetting("WhatsApp:WebhookVerifyToken", "dev-whatsapp-verify-token");
        builder.UseSetting("WhatsApp:AppSecret", "");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            try
            {
                if (Directory.Exists(_storageBasePath))
                {
                    Directory.Delete(_storageBasePath, recursive: true);
                }
            }
            catch
            {
                // Best-effort temp folder cleanup.
            }
        }
    }
}
