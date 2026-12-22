using System.Text;
using KungFood.Domain.Cookbooks;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class CookbookReply
{
    public static CallToolResult FromList(IReadOnlyList<CookbookListing> listed)
    {
        var cookbooks = listed
            .Select(c => new CookbookSummaryOutput(c.Id, c.Name, c.Description, c.RecipeCount))
            .ToList();
        var text = new StringBuilder();
        text.AppendLine(
            cookbooks.Count == 0
                ? "No cookbooks."
                : $"{cookbooks.Count} {(cookbooks.Count == 1 ? "cookbook" : "cookbooks")}:"
        );
        foreach (var (cookbook, number) in cookbooks.Select((c, i) => (c, i + 1)))
        {
            text.Append(
                $"{number}. {cookbook.Name} (id {cookbook.Id}); {cookbook.RecipeCount} {(cookbook.RecipeCount == 1 ? "recipe" : "recipes")}"
            );
            if (!string.IsNullOrWhiteSpace(cookbook.Description))
                text.Append($"; {cookbook.Description}");
            text.AppendLine();
        }
        if (cookbooks.Count > 0)
            text.AppendLine("Use get_cookbook with an id to see a cookbook's recipes.");
        return McpReply.Success(
            text.ToString().TrimEnd(),
            new CookbookListOutput(cookbooks.Count, cookbooks)
        );
    }

    public static CallToolResult From(CookbookContents contents)
    {
        var cookbook = contents.Cookbook;
        var sectionOf = cookbook
            .Sections.SelectMany(x => x.RecipeIds.Select(id => (id, x.Name)))
            .ToDictionary(p => p.id, p => p.Name);
        var recipes = contents
            .Recipes.Select(r => new CookbookRecipeOutput(
                r.Id,
                r.Title,
                sectionOf.GetValueOrDefault(r.Id)
            ))
            .ToList();
        var text = new StringBuilder();
        text.AppendLine(
            $"{cookbook.Name}: {recipes.Count} {(recipes.Count == 1 ? "recipe" : "recipes")} in the cookbook's order."
        );
        if (!string.IsNullOrWhiteSpace(cookbook.Description))
            text.AppendLine(cookbook.Description);
        string? heading = null;
        foreach (var (recipe, number) in recipes.Select((r, i) => (r, i + 1)))
        {
            if (recipe.Section is not null && recipe.Section != heading)
                text.AppendLine(recipe.Section);
            heading = recipe.Section;
            text.AppendLine($"{number}. {recipe.Title} (id {recipe.Id})");
        }
        if (recipes.Count > 0)
            text.AppendLine("Use get_recipe with an id to read one recipe in full.");
        return McpReply.Success(
            text.ToString().TrimEnd(),
            new CookbookOutput(
                cookbook.Id,
                cookbook.Name,
                cookbook.Description,
                recipes.Count,
                recipes
            )
        );
    }
}
