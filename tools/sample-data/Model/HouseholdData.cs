namespace KungFood.SampleData.Model;

public sealed record HouseholdData(
    string Key,
    string Email,
    string DisplayName,
    string Password,
    string? HouseholdName,
    IReadOnlyList<EaterData>? Eaters,
    IReadOnlyList<CookbookData>? Cookbooks,
    IReadOnlyList<CookLogData>? CookLog,
    IReadOnlyList<WeekData>? Weeks,
    IReadOnlyList<PantryLocationData>? Pantry,
    ShoppingData? Shopping,
    IReadOnlyList<MenuData>? Menus
);
