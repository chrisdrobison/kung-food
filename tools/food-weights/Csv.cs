using System.Text;

namespace KungFood.FoodWeights;

/// <summary>A small reader for the quoted CSV the USDA files use: quoted fields, doubled quotes, commas and line breaks inside quotes.</summary>
public static class Csv
{
    /// <summary>The rows of a file, each a map from the header's column names to the field's text.</summary>
    public static IEnumerable<IReadOnlyDictionary<string, string>> Read(string path)
    {
        var records = ReadRecords(File.ReadAllText(path, Encoding.UTF8));
        string[]? header = null;
        foreach (var fields in records)
        {
            if (fields.Count == 1 && fields[0].Length == 0)
                continue;
            if (header is null)
            {
                header = [.. fields.Select(f => f.TrimStart('﻿'))];
                continue;
            }
            var row = new Dictionary<string, string>(header.Length);
            for (var i = 0; i < header.Length; i++)
                row[header[i]] = i < fields.Count ? fields[i] : "";
            yield return row;
        }
    }

    private static IEnumerable<List<string>> ReadRecords(string text)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"')
                    field.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                    quoted = false;
                continue;
            }
            switch (c)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    yield return fields;
                    fields = [];
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }
        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            yield return fields;
        }
    }
}
