namespace KungFood.Domain.Cookbooks;

/// <summary>What came of making or renaming a section.</summary>
public enum CookbookSectionChange
{
    Changed,

    /// <summary>The cookbook, or the section being renamed, is not there.</summary>
    Missing,
    NameTaken,
    Full,
}
