using Deed.Application.Abstractions.Data;
using Deed.Application.Abstractions.Services;
using Deed.Application.Auth.Picture;
using Deed.Application.BankConnections.Service;
using System.Data.Common;
using Deed.Domain.Repositories;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Deed.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class DeedApiFactory : WebApplicationFactory<Api.Program>, IAsyncLifetime
{
    public const string TestUser = "integration-test-user";
    private const string TestDbName = "DeedDB_IntegrationTests";

    private readonly DatabaseProvider _provider = Enum.TryParse<DatabaseProvider>(
        Environment.GetEnvironmentVariable("DEED_TEST_PROVIDER"),
        ignoreCase: true,
        out DatabaseProvider provider)
        ? provider
        : DatabaseProvider.SqlServer;

    private string _connectionString = string.Empty;

    internal string ConnectionString => _connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            string testDir = Path.GetDirectoryName(typeof(DeedApiFactory).Assembly.Location)!;
            config.SetBasePath(testDir)
                .AddJsonFile("appsettings.Testing.json", false)
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DatabaseProvider"] = _provider.ToString() });
        });

        builder.ConfigureTestServices(services =>
        {
            ServiceProvider sp = services.BuildServiceProvider();
            IConfiguration config = sp.GetRequiredService<IConfiguration>();
            string baseConn = Environment.GetEnvironmentVariable("DEED_TEST_CONNECTION")
                ?? config.GetValue<string>(_provider == DatabaseProvider.PostgreSql ? "PostgresTestConnection" : "DatabaseConnection")
                ?? "";

            _connectionString = ReplaceDatabase(baseConn, TestDbName);

            List<ServiceDescriptor> toRemove = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<DeedDbContext>) ||
                d.ServiceType == typeof(DbContextOptions) ||
                d.ServiceType.FullName?.Contains("IDeedDbContext") == true ||
                d.ServiceType.FullName?.Contains("IUnitOfWork") == true ||
                d.ServiceType.FullName?.Contains("HealthCheck") == true ||
                d.ImplementationType?.FullName?.Contains("HealthCheck") == true ||
                (d.ServiceType != typeof(ICronExpressionValidator) &&
                    (d.ServiceType.FullName?.Contains("Quartz") == true ||
                        d.ImplementationType?.FullName?.Contains("Quartz") == true))
            ).ToList();
            foreach (ServiceDescriptor d in toRemove)
            {
                services.Remove(d);
            }

            services.AddSingleton<IBankBackfillTrigger, NoopBankBackfillTrigger>();

            services.RemoveAll<IProfilePictureService>();
            services.AddSingleton<IProfilePictureService, FakeProfilePictureService>();

            services.AddDbContext<DeedDbContext>((svc, options) =>
            {
                UpdateAuditableEntitiesInterceptor interceptor =
                    svc.GetRequiredService<UpdateAuditableEntitiesInterceptor>();
                options.UseDeedDatabase(_provider, _connectionString)
                    .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                    .AddInterceptors(interceptor);
            });

            services.AddScoped<IDeedDbContext>(svc => svc.GetRequiredService<DeedDbContext>());
            services.AddScoped<IUnitOfWork>(svc => svc.GetRequiredService<DeedDbContext>());

            services.AddHealthChecks();

            // Fake authentication
            services.AddAuthentication(o =>
            {
                o.DefaultAuthenticateScheme = "Test";
                o.DefaultChallengeScheme = "Test";
                o.DefaultScheme = "Test";
            }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });
        });
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        await db.Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    private static string ReplaceDatabase(
        string connectionString,
        string newDb)
    {
        DbConnectionStringBuilder builder = new() { ConnectionString = connectionString };
        builder.Remove("Initial Catalog");
        builder.Remove("DB");
        builder["Database"] = newDb;
        return builder.ConnectionString;
    }
}
