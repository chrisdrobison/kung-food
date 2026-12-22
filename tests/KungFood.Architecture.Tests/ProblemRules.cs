using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>Every refusal in Application has a problem type in Web.</summary>
public partial class ProblemRules
{
    [GeneratedRegex(@"\bclass\s+(\w+)\s*(\([^)]*\))?\s*:\s*Error\b")]
    private static partial Regex ErrorSubclass();

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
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
