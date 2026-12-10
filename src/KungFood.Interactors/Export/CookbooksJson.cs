using KungFood.Domain.Cookbooks;

namespace KungFood.Interactors.Export;

/// <summary>Each cookbook's name, description and recipes in the cookbook's order, with where each recipe's file is in the archive.</summary>
internal static class CookbooksJson
{
    public static byte[] Write(
        IReadOnlyList<Cookbook> cookbooks,
        IReadOnlyDictionary<Guid, (string Title, string Path)> recipes
    ) =>
        ExportJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", ExportJson.FormatVersion);
            writer.WriteStartArray("cookbooks");
            foreach (var cookbook in cookbooks)
            {
                writer.WriteStartObject();
                writer.WriteString("id", cookbook.Id);
                writer.WriteString("name", cookbook.Name);
                if (cookbook.Description is { } description)
                    writer.WriteString("description", description);
                writer.WriteStartArray("recipes");
                foreach (var id in cookbook.RecipeIds)
                {
                    if (!recipes.TryGetValue(id, out var recipe))
                        continue;

                    writer.WriteStartObject();
                    writer.WriteString("id", id);
                    writer.WriteString("title", recipe.Title);
                    writer.WriteString("path", recipe.Path);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
}
