using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

// Every way the API says no is a refusal in Application, a problem type in Web, and a line in doc/problems.md.
public partial class ProblemRules
{
    [GeneratedRegex(@"urn:kungfood:problem:[a-z0-9-]+")]
    private static partial Regex ProblemType();

    [GeneratedRegex(@"\bclass\s+(\w+)\s*(\([^)]*\))?\s*:\s*Error\b")]
    private static partial Regex ErrorSubclass();

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert
            .That(
                ProblemType()
                    .Matches("new(\"urn:kungfood:problem:email-taken\", \"x\")")
                    .Single()
                    .Value
            )
            .IsEqualTo("urn:kungfood:problem:email-taken");
        await Assert
            .That(
                ErrorSubclass()
                    .Match("public sealed class EmailTaken() : Error(\"x\");")
                    .Groups[1]
                    .Value
            )
            .IsEqualTo("EmailTaken");
        await Assert
            .That(ErrorSubclass().IsMatch("public sealed class Thing : Exception"))
            .IsFalse();
    }

    [Test]
    public async Task Every_problem_type_the_web_project_names_is_listed_in_doc_problems()
    {
        var named = WebText()
            .SelectMany(text => ProblemType().Matches(text).Select(m => m.Value))
            .Distinct()
            .Order()
            .ToList();
        var listed = File.ReadAllText(Path.Combine(SourceTree.Root, "doc", "problems.md"));

        await Assert
            .That(named)
            .IsNotEmpty()
            .Because(
                "no problem type found in src/KungFood.Web; the rule below would pass vacuously."
            );
        await Assert
            .That(named.Where(type => !listed.Contains(type, StringComparison.Ordinal)))
            .IsEmpty()
            .Because(
                "doc/problems.md lists every problem type the API refuses under. Add the missing ones."
            );
    }

    [Test]
    public async Task Every_refusal_declared_in_Application_is_named_in_the_web_project()
    {
        var refusals = SourceTree
            .CSharpFiles("src/KungFood.Application")
            .SelectMany(file => ErrorSubclass().Matches(file.Text).Select(m => m.Groups[1].Value))
            .Order()
            .ToList();
        var web = string.Join('\n', WebText());

        await Assert
            .That(refusals)
            .IsNotEmpty()
            .Because(
                "no Error subclass found in src/KungFood.Application; the rule below would pass vacuously."
            );
        await Assert
            .That(refusals.Where(name => !Regex.IsMatch(web, $@"\b{name}\b")))
            .IsEmpty()
            .Because(
                "a refusal a use case can give must be turned into a problem by a controller in src/KungFood.Web."
            );
    }

    private static IEnumerable<string> WebText() =>
        SourceTree.CSharpFiles("src/KungFood.Web").Select(file => file.Text);
}
