using System.Text.Json;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Interactors.Export;

/// <summary>The parts of a recipe that schema.org has no place for, or has only as flat text: written inside an open JSON object.</summary>
internal static class RecipeStructureJson
{
    public static void Write(Utf8JsonWriter writer, Recipe recipe)
    {
        if (recipe.Yield is { } yield)
        {
            writer.WriteStartObject("yield");
            if (yield.Amount is { } amount)
                writer.WriteFraction("amount", amount);
            if (yield.AmountTo is { } amountTo)
                writer.WriteFraction("amountTo", amountTo);
            if (yield.Unit is { } unit)
                writer.WriteString("unit", unit);
            writer.WriteEndObject();
        }

        if (recipe.Notes.Count > 0)
        {
            writer.WriteStartArray("notes");
            foreach (var note in recipe.Notes)
                writer.WriteStringValue(note);
            writer.WriteEndArray();
        }

        writer.WriteStartArray("ingredientGroups");
        foreach (var group in recipe.IngredientGroups)
        {
            writer.WriteStartObject();
            writer.WriteString("id", group.Id);
            if (group.Name is { } name)
                writer.WriteString("name", name);
            writer.WriteStartArray("lines");
            foreach (var line in group.Lines)
                WriteLine(writer, line);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();

        writer.WriteStartArray("stepGroups");
        foreach (var group in recipe.StepGroups)
        {
            writer.WriteStartObject();
            writer.WriteString("id", group.Id);
            if (group.Name is { } name)
                writer.WriteString("name", name);
            writer.WriteStartArray("steps");
            foreach (var step in group.Steps)
                WriteStep(writer, step);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteLine(Utf8JsonWriter writer, IngredientLine line)
    {
        writer.WriteStartObject();
        writer.WriteString("id", line.Id);
        writer.WriteString("text", line.Text);
        if (line.Quantity is { } quantity)
        {
            writer.WriteFraction("quantity", quantity.Lo);
            if (quantity is { Kind: QuantityKind.Range, Hi: { } hi })
                writer.WriteFraction("quantityTo", hi);
            if (quantity.Unit is { } unit)
                writer.WriteString("unit", unit.Code);
        }
        if (line.Food is { } food)
            writer.WriteString("food", food);
        if (line.Note is { } note)
            writer.WriteString("note", note);
        writer.WriteEndObject();
    }

    private static void WriteStep(Utf8JsonWriter writer, Step step)
    {
        writer.WriteStartObject();
        writer.WriteString("id", step.Id);
        writer.WriteString("text", step.Text);
        if (step.Links.Count > 0)
        {
            writer.WriteStartArray("links");
            foreach (var link in step.Links)
            {
                writer.WriteStartObject();
                writer.WriteString("lineId", link.LineId);
                writer.WriteNumber("start", link.Start);
                writer.WriteNumber("length", link.Length);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }
}
