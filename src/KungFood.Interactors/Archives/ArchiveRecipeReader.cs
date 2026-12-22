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
        if (root.ValueKind != JsonValueKind.Object || ReadText(root, "@type") != "Recipe")
            throw new ArchiveFileException(NotARecipeFile);
        if (GetChild(root, "kungFood", JsonValueKind.Object) is not { } extension)
            throw new ArchiveFileException(
                "This recipe file has no Kung Food structure, so it was not made by Kung Food."
            );
        var formatVersion = ReadInt(extension, "formatVersion");
        if (formatVersion > 1)
            throw new ArchiveFileException(
                "This recipe file was made by a newer version of Kung Food."
            );
        if (formatVersion != 1)
            throw new ArchiveFileException(NotARecipeFile);

        var facts = new RecipeFactsInput(
            ReadYield(extension),
            ReadMinutes(root, "prepTime"),
            ReadMinutes(root, "cookTime"),
            ReadMinutes(root, "totalTime"),
            [.. EnumerateItems(extension, "notes").Select(ReadPlainText)],
            ReadText(root, "keywords")?.Split(',') ?? []
        );
        var built = RecipeBuilder.Build(
            Guid.CreateVersion7(),
            ReadText(root, "name"),
            [.. EnumerateItems(extension, "ingredientGroups").Select(ReadIngredientGroup)],
            [.. EnumerateItems(extension, "stepGroups").Select(ReadStepGroup)],
            RecipeIdentities.CreateForNewRecipe(),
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
            Provenance = ReadProvenance(extension),
            CopiedFrom = ReadCopiedFrom(extension),
        };
        var image = ReadText(root, "image");
        return new ArchivedRecipe(
            recipe,
            image is not null && image.StartsWith("../photos/", StringComparison.Ordinal)
                ? image[3..]
                : null
        );
    }

    private static IngredientGroupInput ReadIngredientGroup(JsonElement group) =>
        new(
            ReadText(group, "name"),
            [
                .. EnumerateItems(group, "lines")
                    .Select(line =>
                    {
                        var (numerator, denominator) = ReadFraction(line, "quantity");
                        var (numeratorTo, denominatorTo) = ReadFraction(line, "quantityTo");
                        return new IngredientLineInput(
                            ReadText(line, "text"),
                            numerator,
                            denominator,
                            ReadText(line, "unit"),
                            ReadText(line, "food"),
                            ReadText(line, "note"),
                            numeratorTo,
                            denominatorTo,
                            null,
                            ReadText(line, "id")
                        );
                    }),
            ]
        );

    private static StepGroupInput ReadStepGroup(JsonElement group) =>
        new(
            ReadText(group, "name"),
            [
                .. EnumerateItems(group, "steps")
                    .Select(step => new StepInput(
                        ReadText(step, "text"),
                        null,
                        [
                            .. EnumerateItems(step, "links")
                                .Select(link => new StepLinkInput(
                                    null,
                                    ReadText(link, "lineId"),
                                    ReadInt(link, "start"),
                                    ReadInt(link, "length")
                                )),
                        ]
                    )),
            ]
        );

    private static YieldInput? ReadYield(JsonElement extension)
    {
        if (GetChild(extension, "yield", JsonValueKind.Object) is not { } yield)
            return null;

        var (numerator, denominator) = ReadFraction(yield, "amount");
        var (numeratorTo, denominatorTo) = ReadFraction(yield, "amountTo");
        return new YieldInput(
            numerator,
            denominator,
            numeratorTo,
            denominatorTo,
            ReadText(yield, "unit")
        );
    }

    private static RecipeProvenance? ReadProvenance(JsonElement extension)
    {
        if (GetChild(extension, "provenance", JsonValueKind.Object) is not { } provenance)
            return null;

        var source = ReadText(provenance, "sourceUrl");
        var aiModel = ReadText(provenance, "aiModel");
        var fileName = ReadText(provenance, "fileName");
        var tokenName = ReadText(provenance, "assistantTokenName");
        if (
            source?.Length > ImportRules.UrlMaxLength
            || aiModel?.Length > 300
            || fileName?.Length > ImportRules.FileNameMaxLength
            || tokenName?.Length > AccessTokenRules.NameMaxLength
            || !Enum.TryParse<ExtractionSource>(ReadText(provenance, "method"), out var method)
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
                ReadText(provenance, "importedAt") ?? throw new FormatException(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            ),
            ReadInt(provenance, "parserVersion") ?? throw new FormatException(),
            aiModel,
            fileName,
            method == ExtractionSource.AssistantSaved ? tokenName : null
        );
    }

    private static CopiedFrom? ReadCopiedFrom(JsonElement extension)
    {
        if (GetChild(extension, "copiedFrom", JsonValueKind.Object) is not { } copiedFrom)
            return null;

        var name = ReadText(copiedFrom, "householdName");
        var version = ReadInt(copiedFrom, "version");
        if (
            string.IsNullOrWhiteSpace(name)
            || name.Length > HouseholdRules.NameMaxLength
            || !Guid.TryParse(ReadText(copiedFrom, "cookbookId"), out var cookbookId)
            || cookbookId == Guid.Empty
            || !Guid.TryParse(ReadText(copiedFrom, "recipeId"), out var recipeId)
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
                ReadText(copiedFrom, "copiedAt") ?? throw new FormatException(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal
            )
        );
    }

    private static int? ReadMinutes(JsonElement root, string name)
    {
        if (ReadText(root, name) is not { } duration)
            return null;

        var span = XmlConvert.ToTimeSpan(duration);
        return span.Ticks % TimeSpan.TicksPerMinute == 0
            ? (int)span.TotalMinutes
            : throw new FormatException();
    }

    private static (long? Numerator, long? Denominator) ReadFraction(
        JsonElement parent,
        string name
    ) =>
        GetChild(parent, name, JsonValueKind.Object) is { } fraction
            ? (ReadLong(fraction, "numerator"), ReadLong(fraction, "denominator"))
            : (null, null);

    private static JsonElement? GetChild(JsonElement parent, string name, JsonValueKind kind) =>
        parent.TryGetProperty(name, out var child) && child.ValueKind != JsonValueKind.Null
            ? child.ValueKind == kind
                ? child
                : throw new InvalidOperationException()
            : null;

    private static IEnumerable<JsonElement> EnumerateItems(JsonElement parent, string name) =>
        GetChild(parent, name, JsonValueKind.Array) is { } array ? array.EnumerateArray() : [];

    private static string? ReadText(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? ReadPlainText(value)
            : null;

    /// <summary>Reads a string value, refusing other kinds and NUL characters.</summary>
    private static string ReadPlainText(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException();

        var text = value.GetString()!;
        return text.Contains('\0') ? throw new FormatException() : text;
    }

    private static long? ReadLong(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetInt64()
            : null;

    private static int? ReadInt(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.GetInt32()
            : null;
}
