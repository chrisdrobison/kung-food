namespace KungFood.Interactors.Export;

internal static class ArchiveManifestJson
{
    public static byte[] Write(
        DateTimeOffset exportedAt,
        string householdName,
        ArchiveCounts counts
    ) =>
        ExportJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", ExportJson.FormatVersion);
            writer.WriteString("exportedAt", ExportJson.FormatInstant(exportedAt));
            writer.WriteString("household", householdName);
            writer.WriteStartObject("counts");
            writer.WriteNumber("recipes", counts.Recipes);
            writer.WriteNumber("versions", counts.Versions);
            writer.WriteNumber("photos", counts.Photos);
            writer.WriteNumber("photosSkipped", counts.PhotosSkipped);
            writer.WriteNumber("cookbooks", counts.Cookbooks);
            writer.WriteNumber("cookLogEntries", counts.CookLogEntries);
            writer.WriteEndObject();
            writer.WriteEndObject();
        });
}
