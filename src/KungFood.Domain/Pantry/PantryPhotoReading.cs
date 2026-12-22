using System.Text;
using KungFood.Domain.Foods;

namespace KungFood.Domain.Pantry;

/// <summary>
/// The guards on what a model named from photos of a shelf. Pure: the answer is never trusted past the catalogue's own matcher, the model
/// names no id, and a name that matches nothing comes back only as plain text.
/// </summary>
public static class PantryPhotoReading
{
    public const int MaxPhotos = 3;
    public const int MaxPhotoBytes = 20 * 1024 * 1024;
    public const int MaxItems = 60;
    public const int MaxNameLength = 60;
    public const int MaxNotMatched = 20;

    public static PantryPhotoProposal Read(
        PantryPhotoAnswer answer,
        FoodCatalogue catalogue,
        HouseholdPantry pantry
    )
    {
        var foods = new List<PantryPhotoFood>();
        var notMatched = new List<string>();

        foreach (var item in answer.Items.Take(MaxItems))
        {
            var name = item.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
                continue;

            if (catalogue.Match(name) is { } food)
            {
                if (foods.All(f => f.FoodId != food.Id))
                    foods.Add(
                        new PantryPhotoFood(
                            food.Id,
                            food.Name,
                            FindStockingLocation(pantry, food.Id)
                        )
                    );
            }
            else if (
                ToPlainText(name) is { Length: > 0 } plain
                && notMatched.Count < MaxNotMatched
                && !notMatched.Contains(plain, StringComparer.OrdinalIgnoreCase)
            )
                notMatched.Add(plain);
        }

        return new PantryPhotoProposal(foods, notMatched);
    }

    public static Guid? FindStockingLocation(HouseholdPantry pantry, string foodId) =>
        pantry.Locations.FirstOrDefault(l => l.Stock.Any(s => s.FoodId == foodId))?.Id;

    /// <summary>Keeps only letters, digits, spaces and hyphens, with runs of spaces made one.</summary>
    public static string ToPlainText(string name)
    {
        var plain = new StringBuilder(name.Length);
        foreach (var c in name)
            if (char.IsLetterOrDigit(c) || c == '-')
                plain.Append(c);
            else if (char.IsWhiteSpace(c) && plain.Length > 0 && plain[^1] != ' ')
                plain.Append(' ');
        return plain.ToString().Trim();
    }
}
