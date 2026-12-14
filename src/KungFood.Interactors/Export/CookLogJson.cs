using KungFood.Domain.CookLog;

namespace KungFood.Interactors.Export;

internal static class CookLogJson
{
    public static byte[] Write(IReadOnlyList<CookLogEntry> entries) =>
        ExportJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", ExportJson.FormatVersion);
            writer.WriteStartArray("entries");
            foreach (
                var entry in entries
                    .OrderBy(e => e.CookedOn)
                    .ThenBy(e => e.RecordedAt)
                    .ThenBy(e => e.Id)
            )
            {
                writer.WriteStartObject();
                writer.WriteString("cookedOn", entry.CookedOn.ToString("yyyy-MM-dd"));
                writer.WriteFraction("scale", entry.Scale);
                if (entry.Note is not null)
                    writer.WriteString("note", entry.Note);
                writer.WriteStartArray("verdicts");
                foreach (var verdict in entry.Verdicts)
                {
                    writer.WriteStartObject();
                    writer.WriteString("eater", verdict.EaterName);
                    writer.WriteString("verdict", verdict.Verdict.ToString());
                    if (verdict.Note is not null)
                        writer.WriteString("note", verdict.Note);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
}
