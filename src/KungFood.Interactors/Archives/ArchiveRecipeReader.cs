using System.Globalization;
using System.Text.Json;
using System.Xml;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Recipes;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Rebuilds a recipe from a file of ADR 0042: the structure under <c>kungFood</c> and the title, times and keywords beside it. Nothing is parsed
/// from the ingredient text and nothing is calculated. The parts get new ids; a step's links follow their lines through the old line ids.
/// </summary>
internal static class ArchiveRecipeReader
{
    private const string NotARecipeFile = "This is not a recipe file that Kung Food made.";

    private static readonly JsonDocumentOptions Strict = new() { MaxDepth = 16 };

    public static ArchivedRecipe Read(byte[] bytes, DateTimeOffset now)
    {
        try
        {
            return ReadRecipe(bytes, now);
        }
        catch (Exception bad)
            when (bad
                    is JsonException
                        or InvalidOperationException
                        or FormatException
                        or OverflowException
                        or ArgumentException
            )
        {
            throw new ArchiveFileException(NotARecipeFile);
        }
    }

    private static ArchivedRecipe ReadRecipe(byte[] bytes, DateTimeOffset now)
    {
        using var document = JsonDocument.Parse(bytes, Strict);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Text(root, "@type") != "Recipe")
            throw new ArchiveFileException(NotARecipeFile);
        if (Child(root, "kungFood", JsonValueKind.Object) is not { } extension)
            throw new ArchiveFileException(
                "This recipe file has no Kung Food structure, so it was not made by Kung Food."
            );
        var formatVersion = Int(extension, "formatVersion");
        if (formatVersion > 1)
            throw new ArchiveFileException(
                "This recipe file was made by a newer version of Kung Food."
            );
        if (formatVersion != 1)
            throw new ArchiveFileException(NotARecipeFile);

        var facts = new RecipeFactsDraft(
            YieldOf(extension),
            Minutes(root, "prepTime"),
            Minutes(root, "cookTime"),
            Minutes(root, "totalTime"),
            [.. Items(extension, "notes").Select(Plain)],
            Text(root, "keywords")?.Split(',') ?? []
        );
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            Text(root, "name"),
            [.. Items(extension, "ingredientGroups").Select(IngredientGroupOf)],
            [.. Items(extension, "stepGroups").Select(StepGroupOf)],
            RecipeIdentities.ForNew(),
            now,
            now,
            1,
            facts
        );
        if (built.IsFailed)
            throw new ArchiveFileException(
                built.Errors[0] switch
                {
                    RecipeInvalid invalid => $"The recipe's {invalid.Field} {invalid.Reason}.",
                    RecipeTagInvalid invalid => $"The recipe's {invalid.Field} is not a tag.",
                    _ => NotARecipeFile,
                }
            );

        var recipe = built.Value with
        {
            Provenance = ProvenanceOf(extension),
            CopiedFrom = CopiedFromOf(extension),
        };
        var image = Text(root, "image");
        return new ArchivedRecipe(
            recipe,
            image is not null && image.StartsWith("../photos/", StringComparison.Ordinal)
                ? image[3..]
                : null
        );
    }

    private static IngredientGroupDraft IngredientGroupOf(JsonElement group) =>
        new(
            Text(group, "name"),
            [
                .. Items(group, "lines")
                    .Select(line =>
                    {
                        var (numerator, denominator) = Fraction(line, "quantity");
                        var (numeratorTo, denominatorTo) = Fraction(line, "quantityTo");
                        return new IngredientLineDraft(
                            Text(line, "text"),
                            numerator,
                            denominator,
                            Text(line, "unit"),
                            Text(line, "food"),
                            Text(line, "note"),
                            numeratorTo,
                            denominatorTo,
                            null,
                            Text(line, "id")
                        );
                    }),
            ]
        );

    private static StepGroupDraft StepGroupOf(JsonElement group) =>
        new(
            Text(group, "name"),
            [
                .. Items(group, "steps")
                    .Select(step => new StepDraft(
                        Text(step, "text"),
                        null,
                        [
                            .. Items(step, "links")
                                .Select(link => new StepLinkDraft(
                                    null,
                                    Text(link, "lineId"),
                                    Int(link, "start"),
                                    Int(link, "length")
                                )),
                        ]
                    )),
            ]
        );

    private static YieldDraft? YieldOf(JsonElement extension)
    {
        if (Child(extension, "yield", JsonValueKind.Object) is not { } yield)
            return null;

        var (numerator, denominator) = Fraction(yield, "amount");
        var (numeratorTo, denominatorTo) = Fraction(yield, "amountTo");
        return new YieldDraft(
            numerator,
            denominator,
            numeratorTo,
            denominatorTo,
            Text(yield, "unit")
        );
    }

    private static RecipeProvenance? ProvenanceOf(JsonElement extension)
    {
        if (Child(extension, "provenance", JsonValueKind.Object) is not { } provenance)
            return null;

        var source = Text(provenance, "sourceUrl");
        var aiModel = Text(provenance, "aiModel");
        var fileName = Text(provenance, "fileName");
        var tokenName = Text(provenance, "assistantTokenName");
        if (
            source?.Length > ImportRules.UrlMaxLength
            || aiModel?.Length > 300
            || fileName?.Length > ImportRules.FileNameMaxLength
            || tokenName?.Length > AccessTokenRules.NameMaxLength
            || !Enum.TryParse<ExtractionSource>(Text(provenance, "method"), out var method)
            || !Enum.IsDefined(method)
        )
            throw new ArchiveFileException(NotARecipeFile);

        return new RecipeProvenance(
            source is null ? null
                : Uri.TryCreate(source, UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https"
                    ? uri
                : throw new ArchiveFileException(NotARecipeFile),
            method,
            method == ExtractionSource.AssistantSaved ? null : Guid.CreateVersion7(),
            DateTimeOffset.Parse(
                Text(provenance, "importedAt") ?? throw new FormatException(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            ),
            Int(provenance, "parserVersion") ?? throw new FormatException(),
            aiModel,
            fileName,
            method == ExtractionSource.AssistantSaved ? tokenName : null
        );
    }

    private static CopiedFrom? CopiedFromOf(JsonElement extension)
    {
        if (Child(extension, "copiedFrom", JsonValueKind.Object) is not { } copiedFrom)
            return null;

        var name = Text(copiedFrom, "householdName");
        var version = Int(copiedFrom, "version");
        if (
            string.IsNullOrWhiteSpace(name)
            || name.Length > HouseholdRules.NameMaxLength
            || !Guid.TryParse(Text(copiedFrom, "cookbookId"), out var cookbookId)
            || cookbookId == Guid.Empty
            || !Guid.TryParse(Text(copiedFrom, "recipeId"), out var recipeId)
            || recipeId == Guid.Empty
            || version is not > 0
        )
            throw new ArchiveFileException(NotARecipeFile);

        return new CopiedFrom(
            name,
            cookbookId,
            recipeId,
            version.Value,
            DateTimeOffset.Parse(
                Text(copiedFrom, "copiedAt") ?? throw new FormatException(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            )
        );
    }

    private static int? Minutes(JsonElement root, string name)
    {
        if (Text(root, name) is not { } duration)
            return null;

        var span = XmlConvert.ToTimeSpan(duration);
        return span.Ticks % TimeSpan.TicksPerMinute == 0
            ? (int)span.TotalMinutes
            : throw new FormatException();
    }

    private static (long? Numerator, long? Denominator) Fraction(JsonElement parent, string name) =>
        Child(parent, name, JsonValueKind.Object) is { } fraction
            ? (Long(fraction, "numerator"), Long(fraction, "denominator"))
            : (null, null);

    private static JsonElement? Child(JsonElement parent, string name, JsonValueKind kind) =>
        parent.TryGetProperty(name, out var child) && child.ValueKind != JsonValueKind.Null
            ? child.ValueKind == kind
                ? child
                : throw new InvalidOperationException()
            : null;

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        Child(parent, name, JsonValueKind.Array) is { } array ? array.EnumerateArray() : [];

    private static string? Text(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? Plain(value)
            : null;

    /// <summary>Reads a string value, refusing other kinds and NUL characters.</summary>
    private static string Plain(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException();

        var text = value.GetString()!;
        return text.Contains('\0') ? throw new FormatException() : text;
    }

    private static long? Long(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetInt64()
            : null;

    private static int? Int(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetInt32()
            : null;
}
