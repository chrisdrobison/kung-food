namespace KungFood.Domain.Menus;

/// <summary>Why a recipe cannot be added to a menu.</summary>
public enum MenuDishProblem
{
    Full,
    RecipeOnMenu,
}
