using System.Numerics;
using System.Text.Json;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Interactors.Export;

/// <summary>A recipe as a schema.org <c>Recipe</c> document. Pure: the same recipe gives the same bytes. See ADR 0042 for every property.</summary>
internal static class RecipeJsonLd
{
    public const string ContentType = "application/ld+json";

    /// <param name="imagePath">Where the recipe's photo is, relative to the document or absolute; null when the document carries no photo.</param>
    /// <param name="withKungFoodExtension">False for a document other people read: no ids, versions or provenance of ours.</param>
    public static byte[] Write(
        Recipe recipe,
        string? imagePath = null,
        bool withKungFoodExtension = true
    ) =>
        ExportJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("@context", "https://schema.org");
            writer.WriteString("@type", "Recipe");
            writer.WriteString("name", recipe.Title);
            if (recipe.Provenance?.SourceUrl is { } source)
            {
                writer.WriteString("url", source.AbsoluteUri);
                writer.WriteString("isBasedOn", source.AbsoluteUri);
            }
            writer.WriteString("datePublished", ExportJson.FormatInstant(recipe.CreatedAt));
            writer.WriteString("dateModified", ExportJson.FormatInstant(recipe.UpdatedAt));
            if (recipe.Yield is { } yield && FormatYield(yield) is { } yieldText)
                writer.WriteString("recipeYield", yieldText);
            WriteDuration(writer, "prepTime", recipe.PrepMinutes);
            WriteDuration(writer, "cookTime", recipe.CookMinutes);
            WriteDuration(writer, "totalTime", recipe.TotalMinutes);
            if (recipe.Tags.Count > 0)
                writer.WriteString("keywords", string.Join(", ", recipe.Tags));
            if (imagePath is not null)
                writer.WriteString("image", imagePath);

            var lines = recipe.IngredientGroups.SelectMany(g => g.Lines).ToList();
            if (lines.Count > 0)
            {
                writer.WriteStartArray("recipeIngredient");
                foreach (var line in lines)
                    writer.WriteStringValue(line.Text);
                writer.WriteEndArray();
            }

            WriteInstructions(writer, recipe);
            if (withKungFoodExtension)
                WriteExtension(writer, recipe);
            writer.WriteEndObject();
        });

    private static void WriteInstructions(Utf8JsonWriter writer, Recipe recipe)
    {
        var groups = recipe.StepGroups.Where(g => g.Steps.Count > 0).ToList();
        if (groups.Count == 0)
            return;

        writer.WriteStartArray("recipeInstructions");
        foreach (var group in groups)
        {
            if (group.Name is { } name)
            {
                writer.WriteStartObject();
                writer.WriteString("@type", "HowToSection");
                writer.WriteString("name", name);
                writer.WriteStartArray("itemListElement");
                foreach (var step in group.Steps)
                    WriteStep(writer, step);
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            else
            {
                foreach (var step in group.Steps)
                    WriteStep(writer, step);
            }
        }
        writer.WriteEndArray();
    }

    private static void WriteStep(Utf8JsonWriter writer, Step step)
    {
        writer.WriteStartObject();
        writer.WriteString("@type", "HowToStep");
        writer.WriteString("text", step.Text);
        writer.WriteEndObject();
    }

    private static void WriteExtension(Utf8JsonWriter writer, Recipe recipe)
    {
        writer.WriteStartObject("kungFood");
        writer.WriteNumber("formatVersion", ExportJson.FormatVersion);
        writer.WriteString("recipeId", recipe.Id);
        writer.WriteNumber("version", recipe.Version);
        RecipeStructureJson.Write(writer, recipe);
        if (recipe.Provenance is { } provenance)
        {
            writer.WriteStartObject("provenance");
            if (provenance.SourceUrl is { } source)
                writer.WriteString("sourceUrl", source.AbsoluteUri);
            writer.WriteString("kind", provenance.Kind.ToString());
            writer.WriteString("method", provenance.Method.ToString());
            if (provenance.ImportId is { } importId)
                writer.WriteString("importId", importId);
            writer.WriteString("importedAt", ExportJson.FormatInstant(provenance.ImportedAt));
            writer.WriteNumber("parserVersion", provenance.ParserVersion);
            if (provenance.AiModel is { } model)
                writer.WriteString("aiModel", model);
            if (provenance.FileName is { } file)
                writer.WriteString("fileName", file);
            if (provenance.AssistantTokenName is { } token)
                writer.WriteString("assistantTokenName", token);
            if (provenance.AssistantTokenId is { } tokenId)
                writer.WriteString("assistantTokenId", tokenId);
            writer.WriteEndObject();
        }
        if (recipe.CopiedFrom is { } copiedFrom)
        {
            writer.WriteStartObject("copiedFrom");
            writer.WriteString("householdName", copiedFrom.HouseholdName);
            writer.WriteString("cookbookId", copiedFrom.CookbookId);
            writer.WriteString("recipeId", copiedFrom.RecipeId);
            writer.WriteNumber("version", copiedFrom.Version);
            writer.WriteString("copiedAt", ExportJson.FormatInstant(copiedFrom.CopiedAt));
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    private static void WriteDuration(Utf8JsonWriter writer, string name, int? minutes)
    {
        if (minutes is not > 0)
            return;

        var hours = minutes.Value / 60;
        var rest = minutes.Value % 60;
        writer.WriteString(
            name,
            $"PT{(hours > 0 ? $"{hours}H" : "")}{(rest > 0 ? $"{rest}M" : "")}"
        );
    }

    /// <summary>Writes the yield as words, such as "1 1/2 cups", without rounding.</summary>
    private static string? FormatYield(RecipeYield yield)
    {
        var amount = yield.Amount is { } low
            ? yield.AmountTo is { } high
                ? $"{FormatMixedNumber(low)} to {FormatMixedNumber(high)}"
                : FormatMixedNumber(low)
            : null;
        var text = string.Join(" ", new[] { amount, yield.Unit }.Where(part => part is not null));
        return text.Length == 0 ? null : text;
    }

    private static string FormatMixedNumber(Rational amount)
    {
        var whole = BigInteger.Divide(amount.Numerator, amount.Denominator);
        var rest = amount.Numerator - whole * amount.Denominator;
        return rest.IsZero ? $"{whole}"
            : whole.IsZero ? $"{rest}/{amount.Denominator}"
            : $"{whole} {rest}/{amount.Denominator}";
    }
}
