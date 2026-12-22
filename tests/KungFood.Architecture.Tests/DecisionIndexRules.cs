using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>Every decision record has one row in doc/decisions/README.md.</summary>
public partial class DecisionIndexRules
{
    private static readonly string DecisionsDirectory = Path.Combine(
        SourceTree.Root,
        "doc",
        "decisions"
    );

    [GeneratedRegex(@"^\d{4}-.+\.md$")]
    private static partial Regex MatchDecisionFileName();

    [GeneratedRegex(@"\]\((\d{4}-[^)\s]+\.md)\)")]
    private static partial Regex MatchIndexedFile();

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert.That(MatchDecisionFileName().IsMatch("0012-dark-theme.md")).IsTrue();
        await Assert.That(MatchDecisionFileName().IsMatch("README.md")).IsFalse();
        await Assert
            .That(MatchIndexedFile().Match("| [0012](0012-dark-theme.md) | x |").Groups[1].Value)
            .IsEqualTo("0012-dark-theme.md");
    }

    [Test]
    public async Task Every_decision_record_has_a_row_in_the_index()
    {
        var missing = ListDecisionFiles().Except(ListIndexedFiles()).Order().ToList();

        await Assert
            .That(ListDecisionFiles())
            .IsNotEmpty()
            .Because(
                "no decision record found in doc/decisions; the rule below would pass vacuously."
            );
        await Assert
            .That(missing)
            .IsEmpty()
            .Because(
                $"add a row for each to doc/decisions/README.md (number linked to the file, title, area, status): {string.Join(", ", missing)}"
            );
    }

    [Test]
    public async Task Every_row_of_the_index_names_a_decision_record_that_exists()
    {
        var unknown = ListIndexedFiles().Except(ListDecisionFiles()).Order().ToList();

        await Assert
            .That(unknown)
            .IsEmpty()
            .Because(
                $"remove or correct these rows of doc/decisions/README.md, which link to no file: {string.Join(", ", unknown)}"
            );
    }

    private static List<string> ListDecisionFiles() =>
        [
            .. Directory
                .EnumerateFiles(DecisionsDirectory, "*.md")
                .Select(path => Path.GetFileName(path))
                .Where(name => MatchDecisionFileName().IsMatch(name)),
        ];

    private static List<string> ListIndexedFiles() =>
        [
            .. MatchIndexedFile()
                .Matches(File.ReadAllText(Path.Combine(DecisionsDirectory, "README.md")))
                .Select(m => m.Groups[1].Value)
                .Distinct(),
        ];
}
