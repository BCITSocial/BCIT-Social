using Microsoft.Net.Http.Headers;

namespace BCIT_Social.Services;

/// <summary>
/// Lets browsers keep photos instead of downloading them again on every page.
/// </summary>
public static class PhotoCache
{
    /// <summary>
    /// Adds caching headers for a stored photo and checks whether the browser already has it.
    /// </summary>
    /// <param name="context">The current request.</param>
    /// <param name="storageKey">The photo's storage key. Every upload gets a new one.</param>
    /// <param name="neverChanges">
    /// True when this URL always shows the same photo, so the browser doesn't need to ask again.
    /// </param>
    /// <returns>True when the browser's copy is current, so the action can return 304 Not Modified.</returns>
    public static bool BrowserHasCopy(HttpContext context, string storageKey, bool neverChanges)
    {
        var tag = new EntityTagHeaderValue($"\"{storageKey}\"");
        context.Response.Headers.ETag = tag.ToString();
        context.Response.Headers.CacheControl = neverChanges
            ? "private, max-age=31536000, immutable"
            : "private, no-cache";

        return context.Request.GetTypedHeaders().IfNoneMatch
            .Any(candidate => candidate.Compare(tag, useStrongComparison: false));
    }
}
