namespace KungFood.Web.PrintPages;

/// <summary>The recipes of the contents under one heading; <paramref name="Heading"/> is null for those in no section.</summary>
public sealed record PrintContentsPart(string? Heading, IReadOnlyList<PrintContentsEntry> Entries);
