using System.Buffers;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using KungFood.Kitchen;

namespace KungFood.Interactors.Export;

/// <summary>How every JSON file of an export is written: indented, LF line ends, no byte order mark, one final newline, nothing that varies between runs.</summary>
internal static class ExportJson
{
    public const int FormatVersion = 1;

    // Letters stay as themselves; < > & and the apostrophe are escaped, so a file pasted into a page cannot close its script.
    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);

    public static byte[] Write(Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (
            var writer = new Utf8JsonWriter(
                buffer,
                new JsonWriterOptions
                {
                    Indented = true,
                    Encoder = Encoder,
                    NewLine = "\n",
                }
            )
        )
            body(writer);

        buffer.Write("\n"u8);
        return buffer.WrittenSpan.ToArray();
    }

    public static string FormatInstant(DateTimeOffset at) =>
        at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    public static void WriteFraction(this Utf8JsonWriter writer, string name, Rational value)
    {
        writer.WriteStartObject(name);
        writer.WritePropertyName("numerator");
        writer.WriteRawValue(value.Numerator.ToString(CultureInfo.InvariantCulture));
        writer.WritePropertyName("denominator");
        writer.WriteRawValue(value.Denominator.ToString(CultureInfo.InvariantCulture));
        writer.WriteEndObject();
    }
}
