using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.Domain.Imports;

/// <summary>
/// One recipe of a Paprika export as its entry gave it: text fields as written, times still as text, the categories as listed
/// and the photo as the bytes <c>photo_data</c> decoded to (null when absent or not base64). Never holds <c>image_url</c>, which is never read.
/// </summary>
public sealed record PaprikaRecipe(
    string Name,
    string? Ingredients,
    string? Directions,
    string? Notes,
    string? Description,
    string? Servings,
    string? PrepTime,
    string? CookTime,
    string? TotalTime,
    string? Source,
    string? SourceUrl,
    IReadOnlyList<string> Categories,
    string? NutritionalInfo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] byte[]? Photo
)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        MaxDepth = PaprikaRules.JsonMaxDepth,
    };

    /// <summary>The recipe as the snapshot of a chosen recipe keeps it.</summary>
    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    /// <summary>The recipe a snapshot kept, or null when the bytes are not one.</summary>
    public static PaprikaRecipe? FromBytes(byte[] bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<PaprikaRecipe>(bytes, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The recipe's fields as plain text, for a member to read beside the draft: title, ingredients, directions, then the rest.</summary>
    public string BuildReadableText()
    {
        var text = new StringBuilder(Name.Trim());
        AppendSection(text, "Ingredients", Ingredients);
        AppendSection(text, "Directions", Directions);
        AppendSection(text, "Description", Description);
        AppendSection(text, "Notes", Notes);
        AppendSection(text, "Source", Source);
        return text.ToString();

        static void AppendSection(StringBuilder text, string heading, string? body)
        {
            if (!string.IsNullOrWhiteSpace(body))
                text.Append("\n\n").Append(heading).Append('\n').Append(body.Trim());
        }
    }
}
