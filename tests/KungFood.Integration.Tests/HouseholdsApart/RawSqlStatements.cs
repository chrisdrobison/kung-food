using System.Text.RegularExpressions;

namespace KungFood.Integration.Tests.HouseholdsApart;

/// <summary>The SQL text of every raw statement in the Postgres data source's source files, found by the call that runs it.</summary>
public static partial class RawSqlStatements
{
    public sealed record Statement(string File, int Line, string Text);

    public static IReadOnlyList<Statement> FindPostgresStatements()
    {
        var folder = Path.Combine(
            FindRoot(),
            "src",
            "DataSources",
            "KungFood.DataSources.Postgres"
        );
        var statements = new List<Statement>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');
            if (relative.StartsWith("Migrations/") || relative.Split('/').Any(IsBuildOutput))
                continue;

            var source = File.ReadAllText(path);
            foreach (Match call in RawCall().Matches(source))
                statements.Add(
                    new Statement(
                        relative,
                        1 + source.Take(call.Index).Count(c => c == '\n'),
                        ReadLiteralAfter(source, call.Index + call.Length)
                    )
                );
        }
        return statements;
    }

    private static bool IsBuildOutput(string part) => part is "bin" or "obj";

    /// <summary>Reads the string literal at a position, or says that it is not a literal.</summary>
    private static string ReadLiteralAfter(string source, int at)
    {
        while (at < source.Length && char.IsWhiteSpace(source[at]))
            at++;
        while (at < source.Length && source[at] is '$' or '@')
            at++;
        if (string.CompareOrdinal(source, at, "\"\"\"", 0, 3) == 0)
        {
            var end = source.IndexOf("\"\"\"", at + 3, StringComparison.Ordinal);
            return source[(at + 3)..end];
        }
        if (at < source.Length && source[at] == '"')
        {
            var end = at + 1;
            while (source[end] != '"' || source[end - 1] == '\\')
                end++;
            return source[(at + 1)..end];
        }
        return "<not a literal>";
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            directory is not null && !File.Exists(Path.Combine(directory.FullName, "KungFood.slnx"))
        )
            directory = directory.Parent;
        return directory?.FullName
            ?? throw new InvalidOperationException("KungFood.slnx was not found above the test.");
    }

    [GeneratedRegex(
        @"\.(SqlQuery(<[^>]+>)?|ExecuteSql(Raw)?(Async)?|FromSql(Raw)?(Interpolated)?)\s*\("
    )]
    private static partial Regex RawCall();
}
