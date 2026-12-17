namespace KungFood.Domain.RecipeComments;

/// <summary>What a comment may say, and who may delete one.</summary>
public static class RecipeCommentRules
{
    public const int TextMaxLength = 1000;

    /// <summary>The text trimmed, with <c>\r\n</c> made <c>\n</c>; empty when nothing is left. Line breaks inside are kept.</summary>
    public static string CleanText(string? typed) => (typed ?? "").Replace("\r\n", "\n").Trim();

    /// <summary>The first problem with cleaned text, or null.</summary>
    public static RecipeCommentProblem? TextProblem(string cleaned) =>
        cleaned.Length switch
        {
            0 => RecipeCommentProblem.Blank,
            > TextMaxLength => RecipeCommentProblem.TooLong,
            _ => null,
        };

    /// <summary>The writer may, whatever their household may do now, and so may anyone in the household that has the cookbook.</summary>
    public static bool MayDelete(
        RecipeComment comment,
        Guid accountId,
        bool inHouseholdThatHasCookbook
    ) => comment.WrittenBy == accountId || inHouseholdThatHasCookbook;
}
