namespace KungFood.Domain.RecipeComments;

/// <summary>What a comment may say, and who may delete one.</summary>
public static class RecipeCommentRules
{
    public const int TextMaxLength = 1000;

    /// <summary>The text trimmed, with <c>\r\n</c> made <c>\n</c>; empty when nothing is left. Line breaks inside are kept.</summary>
    public static string CleanText(string? typed) => (typed ?? "").Replace("\r\n", "\n").Trim();

    /// <summary>The first problem with cleaned text, or null.</summary>
    public static RecipeCommentProblem? FindTextProblem(string cleaned) =>
        cleaned.Length switch
        {
            0 => RecipeCommentProblem.Blank,
            > TextMaxLength => RecipeCommentProblem.TooLong,
            _ => null,
        };

    /// <summary>Whether the caller wrote the comment or belongs to the cookbook's household.</summary>
    public static bool MayDelete(
        RecipeComment comment,
        Guid accountId,
        bool inHouseholdThatHasCookbook
    ) => comment.WrittenBy == accountId || inHouseholdThatHasCookbook;
}
