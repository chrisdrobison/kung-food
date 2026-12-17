namespace KungFood.Domain.CookbookSharing;

/// <summary>What the household that reads a shared cookbook may do with it. Every member of that household has it.</summary>
public enum CookbookShareRole
{
    /// <summary>Read the cookbook and its recipes.</summary>
    Viewer,

    /// <summary>Also comment on its recipes, not change them.</summary>
    Commenter,

    /// <summary>Also change its recipes and their order, and take recipes out of it. Comments too.</summary>
    Editor,
}
