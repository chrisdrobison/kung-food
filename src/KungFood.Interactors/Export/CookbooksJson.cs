using KungFood.Domain.Cookbooks;

namespace KungFood.Interactors.Export;

/// <summary>
/// Each cookbook's name, colour, description, section names and recipes in the cookbook's order, with where each recipe's file is in the archive,
/// the name of the section it is in, and whether a member chose it for the cover.
/// </summary>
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
                writer.WriteString("colour", cookbook.Colour.ToString());
                if (cookbook.Description is { } description)
                    writer.WriteString("description", description);
                if (cookbook.Sections.Count > 0)
                {
                    writer.WriteStartArray("sections");
                    foreach (var section in cookbook.Sections)
                        writer.WriteStringValue(section.Name);
                    writer.WriteEndArray();
                }
                var sectionOf = cookbook
                    .Sections.SelectMany(s => s.RecipeIds.Select(id => (id, s.Name)))
                    .ToDictionary(p => p.id, p => p.Name);
                writer.WriteStartArray("recipes");
                foreach (var id in cookbook.RecipeIds)
                {
                    if (!recipes.TryGetValue(id, out var recipe))
                        continue;

                    writer.WriteStartObject();
                    writer.WriteString("id", id);
                    writer.WriteString("title", recipe.Title);
                    writer.WriteString("path", recipe.Path);
                    if (sectionOf.TryGetValue(id, out var sectionName))
                        writer.WriteString("section", sectionName);
                    if (id == cookbook.CoverRecipeId)
                        writer.WriteBoolean("cover", true);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
}
