using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Reads and writes a serving time as <c>HH:mm</c>, a wall-clock time to the minute.</summary>
internal sealed class ServeTimeConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm";

    public override TimeOnly Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) =>
        reader.TokenType == JsonTokenType.String
        && TimeOnly.TryParseExact(
            reader.GetString(),
            Format,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var time
        )
            ? time
            : throw new JsonException("A serving time is HH:mm.");

    public override void Write(
        Utf8JsonWriter writer,
        TimeOnly value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
