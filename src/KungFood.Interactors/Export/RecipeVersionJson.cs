using KungFood.Domain.Recipes;

namespace KungFood.Interactors.Export;

/// <summary>One kept version of a recipe: its number, when it was saved, who saved it (a display name, left out when the account is gone) and the recipe as it was.</summary>
internal static class RecipeVersionJson
{
    public static byte[] Write(RecipeSave save, string? savedBy, Recipe recipe) =>
        ExportJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", ExportJson.FormatVersion);
            writer.WriteNumber("version", save.Version);
            writer.WriteString("savedAt", ExportJson.FormatInstant(save.SavedAt));
            if (savedBy is not null)
                writer.WriteString("savedBy", savedBy);

            writer.WriteStartObject("recipe");
            writer.WriteString("title", recipe.Title);
            if (recipe.PrepMinutes is { } prep)
                writer.WriteNumber("prepMinutes", prep);
            if (recipe.CookMinutes is { } cook)
                writer.WriteNumber("cookMinutes", cook);
            if (recipe.TotalMinutes is { } total)
                writer.WriteNumber("totalMinutes", total);
            if (recipe.Tags.Count > 0)
            {
                writer.WriteStartArray("tags");
                foreach (var tag in recipe.Tags)
                    writer.WriteStringValue(tag);
                writer.WriteEndArray();
            }
            RecipeStructureJson.Write(writer, recipe);
            writer.WriteEndObject();

            writer.WriteEndObject();
        });
}
