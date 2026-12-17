namespace KungFood.Domain.CookbookSharing;

/// <summary>What the household that reads a shared cookbook may do with it. Every member of that household has it.</summary>
public enum CookbookShareRole
{
    /// <summary>Read the cookbook and its recipes.</summary>
    Viewer,

    /// <summary>Also change its recipes and their order, and take recipes out of it.</summary>
    Editor,
}
