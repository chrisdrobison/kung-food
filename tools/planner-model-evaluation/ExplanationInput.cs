using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.PlannerModelEvaluation;

public static class ExplanationInput
{
    private static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string For(ExplanationCase c) =>
        JsonSerializer.Serialize(new { days = c.Days }, Plain);
}
