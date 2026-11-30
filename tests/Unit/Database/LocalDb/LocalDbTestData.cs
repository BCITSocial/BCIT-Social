using BCIT_Social.Models;

namespace BCIT_Social.LocalDbTests;

/// <summary>
/// Creates valid, uniquely identified entities for LocalDB tests.
/// </summary>
internal static class LocalDbTestData
{
    /// <summary>
    /// Creates a valid application user with unique identity values.
    /// </summary>
    internal static ApplicationUser CreateUser(
        string prefix = "user")
    {
        var token = Guid.NewGuid().ToString("N");
        var email = $"{prefix}-{token}@my.bcit.ca";

        return new ApplicationUser
        {
            Id = $"{prefix}-{token}",
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            FirstName = "Database",
            LastName = "Test",
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
    }

    /// <summary>
    /// Creates a valid profile belonging to the supplied user.
    /// </summary>
    internal static Profile CreateProfile(
        ApplicationUser user)
    {
        return new Profile
        {
            UserId = user.Id,
            User = user,
            DisplayName = $"Profile {Guid.NewGuid():N}",
            Bio = "Database test profile",
            Program = "CST",
            Campus = "Burnaby"
        };
    }

    /// <summary>
    /// Creates a valid community owned by the supplied user.
    /// </summary>
    internal static Community CreateCommunity(
        ApplicationUser creator)
    {
        return new Community
        {
            CreatorId = creator.Id,
            Creator = creator,
            Name = $"Community {Guid.NewGuid():N}",
            Type = "Academic",
            Description = "Database test community"
        };
    }

    /// <summary>
    /// Creates a valid event with optional community association.
    /// </summary>
    internal static CommunityEvent CreateEvent(
        ApplicationUser creator,
        Community? community = null)
    {
        return new CommunityEvent
        {
            CreatorId = creator.Id,
            Creator = creator,
            Community = community,
            Title = $"Event {Guid.NewGuid():N}",
            EventDate = new DateTime(
                2030,
                5,
                10,
                18,
                0,
                0,
                DateTimeKind.Utc),
            EndsAt = new DateTime(
                2030,
                5,
                10,
                20,
                0,
                0,
                DateTimeKind.Utc),
            Campus = "Burnaby",
            Location = "SE12",
            Description = "Database test event"
        };
    }
}