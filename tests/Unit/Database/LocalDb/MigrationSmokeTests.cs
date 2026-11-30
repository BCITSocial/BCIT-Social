using Microsoft.EntityFrameworkCore;
using BCIT_Social.Data;
using Microsoft.Extensions.DependencyInjection;
namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Confirms that the application migrations create a working SQL Server
/// LocalDB database.
/// </summary>
[Trait("Category", "LocalDb")]
public sealed class MigrationSmokeTests :
    IClassFixture<LocalDbDatabaseFixture>
{
    private readonly LocalDbDatabaseFixture database;

    /// <summary>
    /// Initializes the test with its migrated LocalDB database.
    /// </summary>
    /// <param name="database">
    /// The isolated database fixture supplied by xUnit.
    /// </param>
    public MigrationSmokeTests(
        LocalDbDatabaseFixture database)
    {
        this.database = database;
    }

    /// <summary>
    /// Verifies that EF Core can connect to the migrated test database.
    /// </summary>
    [Fact]
    public async Task MigratedDatabase_CanBeConnectedTo()
    {
        await using var scope = database.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var canConnect =
            await context.Database.CanConnectAsync();

        canConnect.ShouldBeTrue();
    }

    /// <summary>
    /// Verifies that every migration has already been applied to the test
    /// database by the fixture.
    /// </summary>
    [Fact]
    public async Task MigratedDatabase_HasNoPendingMigrations()
    {
        await using var scope = database.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var pendingMigrations =
            (await context.Database
                .GetPendingMigrationsAsync())
            .ToArray();

        pendingMigrations.ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies that at least one migration appears in the database's applied
    /// migration history.
    /// </summary>
    [Fact]
    public async Task MigratedDatabase_ContainsAppliedMigrations()
    {
        await using var scope = database.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var appliedMigrations =
            (await context.Database
                .GetAppliedMigrationsAsync())
            .ToArray();

        appliedMigrations.ShouldNotBeEmpty();
    }
}