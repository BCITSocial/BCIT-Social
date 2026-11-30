using BCIT_Social.Data;
using BCIT_Social.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Verifies create, read, update, and delete operations against the physical
/// Tags table in SQL Server LocalDB.
/// </summary>
[Trait("Category", "LocalDb")]
public sealed class TagCrudDatabaseTests :
    IClassFixture<LocalDbDatabaseFixture>
{
    private readonly LocalDbDatabaseFixture database;

    /// <summary>
    /// Initializes the CRUD tests with an isolated migrated database.
    /// </summary>
    /// <param name="database">
    /// The isolated LocalDB fixture supplied by xUnit.
    /// </param>
    public TagCrudDatabaseTests(
        LocalDbDatabaseFixture database)
    {
        this.database = database;
    }

    /// <summary>
    /// Verifies that inserting a Tag and calling SaveChanges persists a new
    /// row in SQL Server.
    /// </summary>
    [Fact]
    public async Task CreateTag_PersistsNewRow()
    {
        var name =
            $"create-{Guid.NewGuid():N}";

        int tagId;

        await using (var scope = database.CreateScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = new Tags
            {
                Name = name
            };

            context.Tags.Add(tag);

            await context.SaveChangesAsync();

            tagId = tag.Id;
        }

        await using (var verificationScope = database.CreateScope())
        {
            var verificationContext =
                verificationScope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>();

            var storedTag = await verificationContext.Tags
                .AsNoTracking()
                .SingleOrDefaultAsync(tag => tag.Id == tagId);

            storedTag.ShouldNotBeNull();
            storedTag!.Name.ShouldBe(name);
        }
    }

    /// <summary>
    /// Verifies that a previously inserted Tag can be retrieved from SQL
    /// Server by its primary key.
    /// </summary>
    [Fact]
    public async Task ReadTag_ReturnsPersistedRow()
    {
        var name =
            $"read-{Guid.NewGuid():N}";

        int tagId;

        await using (var setupScope = database.CreateScope())
        {
            var setupContext = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = new Tags
            {
                Name = name
            };

            setupContext.Tags.Add(tag);

            await setupContext.SaveChangesAsync();

            tagId = tag.Id;
        }

        await using (var readScope = database.CreateScope())
        {
            var readContext = readScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var result = await readContext.Tags
                .AsNoTracking()
                .SingleAsync(tag => tag.Id == tagId);

            result.Id.ShouldBe(tagId);
            result.Name.ShouldBe(name);
        }
    }

    /// <summary>
    /// Verifies that changing a Tag and calling SaveChanges updates the
    /// corresponding SQL Server row.
    /// </summary>
    [Fact]
    public async Task UpdateTag_PersistsChangedName()
    {
        var originalName =
            $"before-{Guid.NewGuid():N}";

        var updatedName =
            $"after-{Guid.NewGuid():N}";

        int tagId;

        await using (var setupScope = database.CreateScope())
        {
            var setupContext = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = new Tags
            {
                Name = originalName
            };

            setupContext.Tags.Add(tag);

            await setupContext.SaveChangesAsync();

            tagId = tag.Id;
        }

        await using (var updateScope = database.CreateScope())
        {
            var updateContext = updateScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = await updateContext.Tags
                .SingleAsync(tag => tag.Id == tagId);

            tag.Name = updatedName;

            await updateContext.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var verificationContext =
                verificationScope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>();

            var storedName = await verificationContext.Tags
                .AsNoTracking()
                .Where(tag => tag.Id == tagId)
                .Select(tag => tag.Name)
                .SingleAsync();

            storedName.ShouldBe(updatedName);
        }
    }

    /// <summary>
    /// Verifies that deleting a Tag and calling SaveChanges removes the
    /// corresponding row from SQL Server.
    /// </summary>
    [Fact]
    public async Task DeleteTag_RemovesRow()
    {
        var name =
            $"delete-{Guid.NewGuid():N}";

        int tagId;

        await using (var setupScope = database.CreateScope())
        {
            var setupContext = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = new Tags
            {
                Name = name
            };

            setupContext.Tags.Add(tag);

            await setupContext.SaveChangesAsync();

            tagId = tag.Id;
        }

        await using (var deleteScope = database.CreateScope())
        {
            var deleteContext = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var tag = await deleteContext.Tags
                .SingleAsync(tag => tag.Id == tagId);

            deleteContext.Tags.Remove(tag);

            await deleteContext.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var verificationContext =
                verificationScope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>();

            var stillExists = await verificationContext.Tags
                .AsNoTracking()
                .AnyAsync(tag => tag.Id == tagId);

            stillExists.ShouldBeFalse();
        }
    }
}