using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.PlannerModelEvaluation;

public static class WishInput
{
    private static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string For(WishCase c) =>
        JsonSerializer.Serialize(
            new
            {
                wish = c.Text,
                tags = c.Tags,
                days = c.Days,
            },
            Plain
        );
}
