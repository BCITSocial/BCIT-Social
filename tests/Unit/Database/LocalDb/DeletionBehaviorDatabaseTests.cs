using BCIT_Social.Data;
using BCIT_Social.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Verifies important cascade, set-null, and restrict deletion rules against
/// SQL Server LocalDB.
/// </summary>
[Trait("Category", "LocalDb")]
public sealed class DeletionBehaviorDatabaseTests :
    IClassFixture<LocalDbDatabaseFixture>
{
    private readonly LocalDbDatabaseFixture database;

    /// <summary>
    /// Initializes deletion tests with an isolated migrated database.
    /// </summary>
    public DeletionBehaviorDatabaseTests(
        LocalDbDatabaseFixture database)
    {
        this.database = database;
    }

    /// <summary>
    /// Verifies that deleting a user cascades to the user's one-to-one Profile.
    /// </summary>
    [Fact]
    public async Task DeletingUser_CascadesToProfile()
    {
        var user = LocalDbTestData.CreateUser("profile-cascade");
        var profile = LocalDbTestData.CreateProfile(user);
        var userId = user.Id;

        await using (var setupScope = database.CreateScope())
        {
            var context = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(user);
            context.Profiles.Add(profile);

            await context.SaveChangesAsync();
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var storedUser = await context.Users
                .SingleAsync(item => item.Id == userId);

            context.Users.Remove(storedUser);

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            (await context.Users.AnyAsync(
                item => item.Id == userId))
                .ShouldBeFalse();

            (await context.Profiles.AnyAsync(
                item => item.UserId == userId))
                .ShouldBeFalse();
        }
    }

    /// <summary>
    /// Verifies that deleting a Community cascades to membership rows while
    /// preserving Posts and Events by setting their CommunityId values to null.
    /// </summary>
    [Fact]
    public async Task DeletingCommunity_CascadesMembers_AndNullsReferences()
    {
        var creator = LocalDbTestData.CreateUser("community-delete");
        var member = LocalDbTestData.CreateUser("community-member");
        var community =
            LocalDbTestData.CreateCommunity(creator);

        var post = new Post
        {
            AuthorId = creator.Id,
            Author = creator,
            Community = community,
            Title = "Community post",
            Content = "Database deletion test"
        };

        var communityEvent =
            LocalDbTestData.CreateEvent(creator, community);

        var membership = new CommunityMember
        {
            UserId = member.Id,
            User = member,
            Community = community,
            IsModerator = false
        };

        int communityId;
        int postId;
        int eventId;

        await using (var setupScope = database.CreateScope())
        {
            var context = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.AddRange(creator, member);
            context.Communities.Add(community);
            context.CommunityMembers.Add(membership);
            context.Posts.Add(post);
            context.CommunityEvents.Add(communityEvent);

            await context.SaveChangesAsync();

            communityId = community.Id;
            postId = post.Id;
            eventId = communityEvent.Id;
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

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var membershipExists =
                await context.CommunityMembers.AnyAsync(item =>
                    item.CommunityId == communityId);

            var storedPost = await context.Posts
                .AsNoTracking()
                .SingleAsync(item => item.Id == postId);

            var storedEvent = await context.CommunityEvents
                .AsNoTracking()
                .SingleAsync(item => item.Id == eventId);

            membershipExists.ShouldBeFalse();
            storedPost.CommunityId.ShouldBeNull();
            storedEvent.CommunityId.ShouldBeNull();
        }
    }

    /// <summary>
    /// Verifies that deleting an Event cascades to its RSVP rows while
    /// preserving the users who created those RSVPs.
    /// </summary>
    [Fact]
    public async Task DeletingEvent_CascadesToRsvps()
    {
        var creator = LocalDbTestData.CreateUser("event-creator");
        var attendee = LocalDbTestData.CreateUser("event-attendee");

        var communityEvent =
            LocalDbTestData.CreateEvent(creator);

        var rsvp = new EventRsvp
        {
            Event = communityEvent,
            UserId = attendee.Id,
            User = attendee,
            Going = true
        };

        int eventId;
        var attendeeId = attendee.Id;

        await using (var setupScope = database.CreateScope())
        {
            var context = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.AddRange(creator, attendee);
            context.CommunityEvents.Add(communityEvent);
            context.EventRsvps.Add(rsvp);

            await context.SaveChangesAsync();

            eventId = communityEvent.Id;
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var storedEvent = await context.CommunityEvents
                .SingleAsync(item => item.Id == eventId);

            context.CommunityEvents.Remove(storedEvent);

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var eventExists = await context.CommunityEvents
                .AnyAsync(item => item.Id == eventId);

            var rsvpExists = await context.EventRsvps
                .AnyAsync(item => item.EventId == eventId);

            var attendeeExists = await context.Users
                .AnyAsync(item => item.Id == attendeeId);

            eventExists.ShouldBeFalse();
            rsvpExists.ShouldBeFalse();
            attendeeExists.ShouldBeTrue();
        }
    }

    /// <summary>
    /// Verifies that deleting a Post cascades to its Comments and PostPhotos
    /// while preserving the author.
    /// </summary>
    [Fact]
    public async Task DeletingPost_CascadesToCommentsAndPhotos()
    {
        var author = LocalDbTestData.CreateUser("post-author");

        var post = new Post
        {
            AuthorId = author.Id,
            Author = author,
            Title = "Post deletion test",
            Content = "Post content"
        };

        var comment = new Comments
        {
            AuthorId = author.Id,
            Author = author,
            Post = post,
            Content = "Test comment"
        };

        var photo = new PostPhoto
        {
            Post = post,
            StorageKey = $"test/{Guid.NewGuid():N}.jpg",
            OriginalFileName = "photo.jpg",
            ContentType = "image/jpeg",
            FileSizeBytes = 100,
            DisplayOrder = 0
        };

        int postId;
        var authorId = author.Id;

        await using (var setupScope = database.CreateScope())
        {
            var context = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(author);
            context.Posts.Add(post);
            context.Comments.Add(comment);
            context.PostPhotos.Add(photo);

            await context.SaveChangesAsync();

            postId = post.Id;
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var storedPost = await context.Posts
                .SingleAsync(item => item.Id == postId);

            context.Posts.Remove(storedPost);

            await context.SaveChangesAsync();
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            (await context.Posts.AnyAsync(
                item => item.Id == postId))
                .ShouldBeFalse();

            (await context.Comments.AnyAsync(
                item => item.PostId == postId))
                .ShouldBeFalse();

            (await context.PostPhotos.AnyAsync(
                item => item.PostId == postId))
                .ShouldBeFalse();

            (await context.Users.AnyAsync(
                item => item.Id == authorId))
                .ShouldBeTrue();
        }
    }

    /// <summary>
    /// Verifies that SQL Server rejects deletion of a user who is still the
    /// required author of a Post.
    /// </summary>
    [Fact]
    public async Task DeletingPostAuthor_IsRestricted()
    {
        var author = LocalDbTestData.CreateUser("restricted-author");

        var post = new Post
        {
            AuthorId = author.Id,
            Author = author,
            Title = "Restricted author test",
            Content = "The author must remain."
        };

        var authorId = author.Id;
        int postId;

        await using (var setupScope = database.CreateScope())
        {
            var context = setupScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Users.Add(author);
            context.Posts.Add(post);

            await context.SaveChangesAsync();

            postId = post.Id;
        }

        await using (var deleteScope = database.CreateScope())
        {
            var context = deleteScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var storedAuthor = await context.Users
                .SingleAsync(item => item.Id == authorId);

            context.Users.Remove(storedAuthor);

            await Should.ThrowAsync<DbUpdateException>(
                async () => await context.SaveChangesAsync());
        }

        await using (var verificationScope = database.CreateScope())
        {
            var context = verificationScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            (await context.Users.AnyAsync(
                item => item.Id == authorId))
                .ShouldBeTrue();

            (await context.Posts.AnyAsync(
                item => item.Id == postId))
                .ShouldBeTrue();
        }
    }
}