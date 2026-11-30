using BCIT_Social.Tests.Support;
using BCIT_Social.ViewModels;

namespace BCIT_Social.Tests.Unit.Presentation;

/// <summary>
/// Validation rules for editing posts and creating community posts (UT-02).
/// </summary>
public class PostValidationTests
{
    [Theory]
    //          title    tagId content  expectedInvalid
    [InlineData("Hello", 1, "Body", "")]
    [InlineData("", 1, "Body", "Title")]
    [InlineData(null, 1, "Body", "Title")]
    [InlineData("#150", 1, "Body", "")]
    [InlineData("#151", 1, "Body", "Title")]
    [InlineData("Hello", 0, "Body", "TagId")]
    [InlineData("Hello", -1, "Body", "TagId")]
    [InlineData("Hello", 1, "", "Content")]
    [InlineData("Hello", 1, null, "Content")]
    [InlineData("Hello", 1, "#5000", "")]
    [InlineData("Hello", 1, "#5001", "Content")]
    [InlineData("", 0, "", "Content,TagId,Title")]
    public void EditPostViewModel_Validation(string? title, int tagId, string? content, string expectedInvalid)
    {
        title = ExpandLengthToken(title);
        content = ExpandLengthToken(content);

        var model = new EditPostViewModel
        {
            Id = 1,
            Title = title!,
            TagId = tagId,
            Content = content!,
        };

        string.Join(",", TestHelpers.InvalidMembers(model)).ShouldBe(expectedInvalid);
    }

    [Theory]
    //          title    content  tagId expectedInvalid
    [InlineData("Hello", "Body", null, "")]
    [InlineData("Hello", "Body", 1, "")]
    [InlineData("", "Body", 1, "Title")]
    [InlineData(null, "Body", 1, "Title")]
    [InlineData("#150", "Body", 1, "")]
    [InlineData("#151", "Body", 1, "Title")]
    [InlineData("Hello", "", 1, "Content")]
    [InlineData("Hello", null, 1, "Content")]
    [InlineData("Hello", "#5000", 1, "")]
    [InlineData("Hello", "#5001", 1, "Content")]
    [InlineData("", "", null, "Content,Title")]
    public void CommunityPostFormViewModel_Validation(string? title, string? content, int? tagId, string expectedInvalid)
    {
        title = ExpandLengthToken(title);
        content = ExpandLengthToken(content);

        var model = new CommunityPostFormViewModel
        {
            Title = title!,
            Content = content!,
            TagId = tagId,
        };

        string.Join(",", TestHelpers.InvalidMembers(model)).ShouldBe(expectedInvalid);
    }

    private static string? ExpandLengthToken(string? value)
    {
        return value switch
        {
            "#150" => new string('a', 150),
            "#151" => new string('a', 151),
            "#5000" => new string('a', 5000),
            "#5001" => new string('a', 5001),
            _ => value,
        };
    }
}
