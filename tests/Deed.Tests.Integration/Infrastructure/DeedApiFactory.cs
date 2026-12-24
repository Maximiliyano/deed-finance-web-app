using Deed.Application.Abstractions.Data;
using Deed.Application.Abstractions.Services;
using Deed.Application.Auth.Picture;
using Deed.Application.BankConnections.Service;
using System.Data.Common;
using Deed.Domain.Repositories;
using Deed.Infrastructure.Persistence;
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
using Npgsql;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class DeedApiFactory : WebApplicationFactory<Api.Program>, IAsyncLifetime
{
    public const string TestUser = "integration-test-user";
    private const string TestDbName = "deed_integration_tests";

    private string _connectionString = string.Empty;

    static DeedApiFactory() => TestEnvironmentDefaults.Apply();

    internal string ConnectionString => _connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            string testDir = Path.GetDirectoryName(typeof(DeedApiFactory).Assembly.Location)!;
            config.SetBasePath(testDir)
                .AddJsonFile("appsettings.Testing.json", false)
                .AddInMemoryCollection(DotEnvConnection())
                .AddEnvironmentVariables();
        });

        builder.ConfigureTestServices(services =>
        {
            ServiceProvider sp = services.BuildServiceProvider();
            IConfiguration config = sp.GetRequiredService<IConfiguration>();
            string baseConn = config.GetValue<string>("DatabaseConnection") ?? string.Empty;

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
                options.UseDeedDatabase(_connectionString)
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

    public new HttpClient CreateClient()
    {
        HttpClient client = CreateDefaultClient(new ServerErrorBodyHandler());
        client.BaseAddress = new Uri("http://localhost");

        return client;
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        try
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }
        catch (Exception exception) when (HasNpgsqlCause(exception))
        {
            throw new InvalidOperationException(
                $"Cannot reach the integration test PostgreSQL ({TestDatabaseConnection.Describe(_connectionString)}). " +
                $"Start it with 'docker compose up -d deed.postgres' (the POSTGRES_* values of the repository .env are used) or set the DatabaseConnection environment variable. " +
                $"The role needs CREATEDB; after changing POSTGRES_PASSWORD in .env run 'docker compose down -v' because the volume keeps the first password.",
                exception);
        }
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        await db.Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    private static Dictionary<string, string?> DotEnvConnection()
    {
        var connection = TestDatabaseConnection.FromDotEnv();

        return connection is null
            ? []
            : new Dictionary<string, string?> { ["DatabaseConnection"] = connection };
    }

    private static bool HasNpgsqlCause(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is NpgsqlException)
            {
                return true;
            }
        }

        return false;
    }

    private static string ReplaceDatabase(
        string connectionString,
        string newDb)
    {
        DbConnectionStringBuilder builder = new() { ConnectionString = connectionString };
        builder.Remove("DB");
        builder["Database"] = newDb;
        return builder.ConnectionString;
    }
}
