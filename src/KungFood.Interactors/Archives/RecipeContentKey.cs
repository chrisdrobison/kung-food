using System.Buffers;
using System.Security.Cryptography;
using System.Text.Json;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Interactors.Archives;

/// <summary>
/// What two recipes are compared by to tell that one is already here: everything a member wrote (title, yield, times, notes, tags, groups, lines, steps and
/// their links) and none of what the system made (ids, dates, version, where it came from, its photo). A link names its line by its place in the recipe.
/// </summary>
internal static class RecipeContentKey
{
    public static string Compute(Recipe recipe)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            var places = recipe
                .IngredientGroups.SelectMany(g => g.Lines)
                .Select((line, place) => (line.Id, place))
                .ToDictionary(l => l.Id, l => l.place);

            writer.WriteStartObject();
            writer.WriteString("title", recipe.Title);
            if (recipe.Yield is { } yield)
            {
                writer.WriteStartArray("yield");
                writer.WriteStringValue(Show(yield.Amount));
                writer.WriteStringValue(Show(yield.AmountTo));
                writer.WriteStringValue(yield.Unit);
                writer.WriteEndArray();
            }
            writer.WriteStartArray("minutes");
            foreach (
                var minutes in new[] { recipe.PrepMinutes, recipe.CookMinutes, recipe.TotalMinutes }
            )
                writer.WriteStringValue(minutes?.ToString());
            writer.WriteEndArray();
            WriteTexts(writer, "notes", recipe.Notes);
            WriteTexts(writer, "tags", recipe.Tags);

            writer.WriteStartArray("ingredients");
            foreach (var group in recipe.IngredientGroups)
            {
                writer.WriteStartArray();
                writer.WriteStringValue(group.Name);
                foreach (var line in group.Lines)
                {
                    writer.WriteStartArray();
                    writer.WriteStringValue(line.Text);
                    writer.WriteStringValue(line.Quantity?.Kind.ToString());
                    writer.WriteStringValue(Show(line.Quantity?.Lo));
                    writer.WriteStringValue(Show(line.Quantity?.Hi));
                    writer.WriteStringValue(line.Quantity?.Unit?.Code);
                    writer.WriteStringValue(line.Food);
                    writer.WriteStringValue(line.Note);
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("steps");
            foreach (var group in recipe.StepGroups)
            {
                writer.WriteStartArray();
                writer.WriteStringValue(group.Name);
                foreach (var step in group.Steps)
                {
                    writer.WriteStartArray();
                    writer.WriteStringValue(step.Text);
                    foreach (var link in step.Links)
                        writer.WriteStringValue(
                            $"{places.GetValueOrDefault(link.LineId, -1)}:{link.Start}:{link.Length}"
                        );
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Convert.ToHexStringLower(SHA256.HashData(buffer.WrittenSpan));
    }

    private static void WriteTexts(Utf8JsonWriter writer, string name, IEnumerable<string> texts)
    {
        writer.WriteStartArray(name);
        foreach (var text in texts)
            writer.WriteStringValue(text);
        writer.WriteEndArray();
    }

    private static string? Show(Rational? amount) =>
        amount is { } value ? $"{value.Numerator}/{value.Denominator}" : null;
}
