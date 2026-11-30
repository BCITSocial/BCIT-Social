using BCIT_Social.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Verifies CRUD operations for the application's most important relational
/// entities against SQL Server LocalDB.
/// </summary>
[Trait("Category", "LocalDb")]
public sealed class CoreEntityCrudDatabaseTests :
    IClassFixture<LocalDbDatabaseFixture>
{
    private readonly LocalDbDatabaseFixture database;

    /// <summary>
    /// Initializes the CRUD tests with an isolated migrated database.
    /// </summary>
    public CoreEntityCrudDatabaseTests(
        LocalDbDatabaseFixture database)
    {
        this.database = database;
    }

    /// <summary>
    /// Verifies that a Profile can be created, read, updated, and deleted while
    /// its associated application user remains in the database.
    /// </summary>
    [Fact]
    public async Task Profile_SupportsCompleteCrudLifecycle()
    {
        var user = LocalDbTestData.CreateUser("profile");
        var profile = LocalDbTestData.CreateProfile(user);
        var userId = user.Id;

        await using (var createScope = database.CreateScope())
        {
            var context = createScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(user);
            context.Profiles.Add(profile);

            await context.SaveChangesAsync();
        }

        await using (var readScope = database.CreateScope())
        {
            var context = readScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Profiles
                .AsNoTracking()
                .SingleAsync(item => item.UserId == userId);

            stored.DisplayName.ShouldBe(profile.DisplayName);
            stored.Program.ShouldBe("CST");
            stored.Campus.ShouldBe("Burnaby");
        }

        await using (var updateScope = database.CreateScope())
        {
            var context = updateScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Profiles
                .SingleAsync(item => item.UserId == userId);

            stored.DisplayName = "Updated Profile";
            stored.Program = "Computer Systems";
            stored.Campus = "Downtown";

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Profiles
                .AsNoTracking()
                .SingleAsync(item => item.UserId == userId);

            stored.DisplayName.ShouldBe("Updated Profile");
            stored.Program.ShouldBe("Computer Systems");
            stored.Campus.ShouldBe("Downtown");
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Profiles
                .SingleAsync(item => item.UserId == userId);

            context.Profiles.Remove(stored);

            await context.SaveChangesAsync();
        }

        await using (var finalScope = database.CreateScope())
        {
            var context = finalScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var profileExists = await context.Profiles
                .AnyAsync(item => item.UserId == userId);

            var userExists = await context.Users
                .AnyAsync(item => item.Id == userId);

            profileExists.ShouldBeFalse();
            userExists.ShouldBeTrue();
        }
    }

    /// <summary>
    /// Verifies that a Community can be created, read, updated, and deleted
    /// while its creator remains in the database.
    /// </summary>
    [Fact]
    public async Task Community_SupportsCompleteCrudLifecycle()
    {
        var creator = LocalDbTestData.CreateUser("community-owner");
        var community =
            LocalDbTestData.CreateCommunity(creator);

        var creatorId = creator.Id;
        int communityId;

        await using (var createScope = database.CreateScope())
        {
            var context = createScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(creator);
            context.Communities.Add(community);

            await context.SaveChangesAsync();

            communityId = community.Id;
        }

        await using (var readScope = database.CreateScope())
        {
            var context = readScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Communities
                .AsNoTracking()
                .SingleAsync(item => item.Id == communityId);

            stored.CreatorId.ShouldBe(creatorId);
            stored.Name.ShouldBe(community.Name);
            stored.Type.ShouldBe("Academic");
        }

        await using (var updateScope = database.CreateScope())
        {
            var context = updateScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Communities
                .SingleAsync(item => item.Id == communityId);

            stored.Name = "Updated Community";
            stored.Type = "Social";
            stored.Description = "Updated description";

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Communities
                .AsNoTracking()
                .SingleAsync(item => item.Id == communityId);

            stored.Name.ShouldBe("Updated Community");
            stored.Type.ShouldBe("Social");
            stored.Description.ShouldBe("Updated description");
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.Communities
                .SingleAsync(item => item.Id == communityId);

            context.Communities.Remove(stored);

            await context.SaveChangesAsync();
        }

        await using (var finalScope = database.CreateScope())
        {
            var context = finalScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var communityExists = await context.Communities
                .AnyAsync(item => item.Id == communityId);

            var creatorExists = await context.Users
                .AnyAsync(item => item.Id == creatorId);

            communityExists.ShouldBeFalse();
            creatorExists.ShouldBeTrue();
        }
    }

    /// <summary>
    /// Verifies that a CommunityEvent can be created, read, updated, and
    /// deleted while its creator and community remain in the database.
    /// </summary>
    [Fact]
    public async Task CommunityEvent_SupportsCompleteCrudLifecycle()
    {
        var creator = LocalDbTestData.CreateUser("event-owner");
        var community =
            LocalDbTestData.CreateCommunity(creator);

        var communityEvent =
            LocalDbTestData.CreateEvent(creator, community);

        var creatorId = creator.Id;
        int communityId;
        int eventId;

        await using (var createScope = database.CreateScope())
        {
            var context = createScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(creator);
            context.Communities.Add(community);
            context.CommunityEvents.Add(communityEvent);

            await context.SaveChangesAsync();

            communityId = community.Id;
            eventId = communityEvent.Id;
        }

        await using (var readScope = database.CreateScope())
        {
            var context = readScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.CommunityEvents
                .AsNoTracking()
                .SingleAsync(item => item.Id == eventId);

            stored.CreatorId.ShouldBe(creatorId);
            stored.CommunityId.ShouldBe(communityId);
            stored.Title.ShouldBe(communityEvent.Title);
            stored.Campus.ShouldBe("Burnaby");
        }

        var updatedEnd = new DateTime(
            2030,
            5,
            10,
            21,
            30,
            0,
            DateTimeKind.Utc);

        await using (var updateScope = database.CreateScope())
        {
            var context = updateScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.CommunityEvents
                .SingleAsync(item => item.Id == eventId);

            stored.Title = "Updated Event";
            stored.Location = "SW1";
            stored.Description = "Updated event description";
            stored.EndsAt = updatedEnd;

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.CommunityEvents
                .AsNoTracking()
                .SingleAsync(item => item.Id == eventId);

            stored.Title.ShouldBe("Updated Event");
            stored.Location.ShouldBe("SW1");
            stored.Description.ShouldBe(
                "Updated event description");
            stored.EndsAt.ShouldBe(updatedEnd);
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var stored = await context.CommunityEvents
                .SingleAsync(item => item.Id == eventId);

            context.CommunityEvents.Remove(stored);

            await context.SaveChangesAsync();
        }

        await using (var finalScope = database.CreateScope())
        {
            var context = finalScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var eventExists = await context.CommunityEvents
                .AnyAsync(item => item.Id == eventId);

            var communityExists = await context.Communities
                .AnyAsync(item => item.Id == communityId);

            var creatorExists = await context.Users
                .AnyAsync(item => item.Id == creatorId);

            eventExists.ShouldBeFalse();
            communityExists.ShouldBeTrue();
            creatorExists.ShouldBeTrue();
        }
    }
}