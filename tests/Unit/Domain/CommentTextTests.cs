using BCIT_Social.Core.Comments;
using BCIT_Social.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BCIT_Social.Tests.Unit.Domain;

public class CommentTextTests
{
    // UT-27
    public static TheoryData<string?, CommentTextError, int> Cases => new()
    {
        { null, CommentTextError.Empty, 0 },
        { "", CommentTextError.Empty, 0 },
        { "   \n\t ", CommentTextError.Empty, 0 },
        { "Nice post!", CommentTextError.None, 10 },
        { "  Nice post!  ", CommentTextError.None, 10 },
        { new string('a', CommentText.MAX_LENGTH), CommentTextError.None, 1000 },
        { new string('a', CommentText.MAX_LENGTH + 1), CommentTextError.TooLong, 0 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validate_EnforcesNonEmptyAndMaxCharacterLimit(
        string? raw,
        CommentTextError expectedError,
        int expectedLength)
    {
        var result = CommentText.Validate(raw);

        result.Error.ShouldBe(expectedError);
        result.IsValid.ShouldBe(expectedError == CommentTextError.None);
        (result.Text?.Length ?? 0).ShouldBe(expectedLength);
    }

    [Fact]
    public void CommentController_EnforcesMatchingCharacterLimit()
    {
        var controllerPath = TestHelpers.WebProjectPath("Controllers", "CommentController.cs");
        var root = CSharpSyntaxTree
            .ParseText(File.ReadAllText(controllerPath), path: controllerPath)
            .GetCompilationUnitRoot();

        var createMethod = root
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single(method => method.Identifier.ValueText == "Create");

        var hasLimitCheck = createMethod
            .DescendantNodes()
            .OfType<BinaryExpressionSyntax>()
            .Any(expr =>
                expr.IsKind(SyntaxKind.GreaterThanExpression)
                && expr.Left.ToString() == "content.Length"
                && expr.Right is LiteralExpressionSyntax literal
                && int.TryParse(literal.Token.ValueText, out int limit)
                && limit == CommentText.MAX_LENGTH);

        hasLimitCheck.ShouldBeTrue(
            $"CommentController.Create must enforce content.Length > {CommentText.MAX_LENGTH}.");
    }
}
