namespace KungFood.Domain.Recipes;

public static class RecipeRules
{
    public const int TitleMaxLength = 200;
    public const int GroupNameMaxLength = 100;
    public const int LineTextMaxLength = 1000;
    public const int FoodMaxLength = 200;
    public const int NoteMaxLength = 500;
    public const int StepTextMaxLength = 5000;

    public static string CleanTitle(string? title) => (title ?? "").Trim();

    /// <summary>A name, food or note with its edges trimmed; null when nothing is left.</summary>
    public static string? CleanOptional(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
