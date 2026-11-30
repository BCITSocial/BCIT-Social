using BCIT_Social.Data;
using BCIT_Social.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Creates an isolated SQL Server LocalDB database, applies the application's
/// migrations, and deletes the database after the test class finishes.
/// </summary>
public sealed class LocalDbDatabaseFixture : IAsyncLifetime
{
    private const string DATABASE_PREFIX =
        "BCIT_Social_LocalDbTests_";

    private ServiceProvider? serviceProvider;

    /// <summary>
    /// Gets the unique name assigned to this test database.
    /// </summary>
    public string DatabaseName { get; private set; } = "";

    /// <summary>
    /// Gets the connection string for this test database.
    /// </summary>
    public string ConnectionString { get; private set; } = "";

    /// <summary>
    /// Creates the service provider, database, and EF Core schema.
    /// </summary>
    public async Task InitializeAsync()
    {
        DatabaseName =
            DATABASE_PREFIX + Guid.NewGuid().ToString("N");

        ConnectionString =
            "Server=(localdb)\\MSSQLLocalDB;" +
            $"Database={DatabaseName};" +
            "Trusted_Connection=True;" +
            "MultipleActiveResultSets=True;" +
            "TrustServerCertificate=True";

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(ConnectionString));

        services
            .AddDefaultIdentity<ApplicationUser>(
                options =>
                    options.SignIn.RequireConfirmedAccount = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        serviceProvider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });

        await using var scope = CreateScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await context.Database.MigrateAsync();
    }

    /// <summary>
    /// Creates a dependency-injection scope containing an ApplicationDbContext
    /// configured the same way as the application.
    /// </summary>
    public AsyncServiceScope CreateScope()
    {
        if (serviceProvider is null)
        {
            throw new InvalidOperationException(
                "The database fixture has not been initialized.");
        }

        return serviceProvider.CreateAsyncScope();
    }

    /// <summary>
    /// Creates a raw SQL connection to the isolated database.
    /// </summary>
    public SqlConnection CreateConnection()
    {
        return new SqlConnection(ConnectionString);
    }

    /// <summary>
    /// Deletes the isolated test database and disposes the service provider.
    /// </summary>
    public async Task DisposeAsync()
    {
        if (!DatabaseName.StartsWith(
                DATABASE_PREFIX,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing to delete a database without the test prefix.");
        }

        if (serviceProvider is null)
        {
            return;
        }

        try
        {
            SqlConnection.ClearAllPools();

            await using var scope = CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            await context.Database.EnsureDeletedAsync();

            SqlConnection.ClearAllPools();
        }
        finally
        {
            await serviceProvider.DisposeAsync();
            serviceProvider = null;
        }
    }
}