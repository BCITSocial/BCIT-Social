namespace BCIT_Social.Core.Comments;

public enum CommentTextError
{
    None,
    Empty,
    TooLong,
}

public readonly record struct CommentTextResult(string? Text, CommentTextError Error)
{
    public bool IsValid => Error == CommentTextError.None;
}

/// <summary>Validation rules for post comments and replies (matching CommentController.Create).</summary>
public static class CommentText
{
    public const int MAX_LENGTH = 1000;

    public static CommentTextResult Validate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new(null, CommentTextError.Empty);
        }

        if (raw.Length > MAX_LENGTH)
        {
            return new(null, CommentTextError.TooLong);
        }

        return new(raw.Trim(), CommentTextError.None);
    }
}
