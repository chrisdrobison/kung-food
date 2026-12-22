using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>Reads type declarations from source text; a top-level type starts in column 0.</summary>
internal static class TypeDeclarations
{
    private const string Modifiers =
        @"(?:(?:public|internal|private|protected|file|sealed|static|abstract|partial|readonly|ref|unsafe|new)\s+)*";

    private const string Declaration =
        Modifiers
        + @"(?<kind>record\s+struct|record\s+class|record|class|interface|enum|struct)\s+(?<name>[A-Za-z_]\w*)";

    private static readonly Regex TopLevelPattern = new("^" + Declaration, RegexOptions.Multiline);

    private static readonly Regex AnyPattern = new(
        @"^[ \t]*" + Declaration,
        RegexOptions.Multiline
    );

    private static readonly Regex BlockNamespacePattern = new(
        @"^\s*namespace\s+[\w.]+\s*\{",
        RegexOptions.Multiline
    );

    public static IReadOnlyList<TypeDeclaration> ReadTopLevelDeclarations(string source) =>
        Read(TopLevelPattern, source);

    public static IReadOnlyList<TypeDeclaration> ReadAllDeclarations(string source) =>
        Read(AnyPattern, source);

    public static bool UsesBlockScopedNamespace(string source) =>
        BlockNamespacePattern.IsMatch(source);

    private static List<TypeDeclaration> Read(Regex pattern, string source) =>
        [
            .. pattern
                .Matches(source)
                .Select(m => new TypeDeclaration(
                    Regex.Replace(m.Groups["kind"].Value, @"\s+", " "),
                    m.Groups["name"].Value
                )),
        ];
}
