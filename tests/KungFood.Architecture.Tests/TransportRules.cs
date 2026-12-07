using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

// The HTTP transport is controllers whose actions declare every response they can give.
public partial class TransportRules
{
    private static readonly string WebDirectory = Path.Combine(SourceTree.Root, "src", "KungFood.Web");

    [GeneratedRegex(@"\bMap(Get|Post|Put|Patch|Delete|Methods)\b")]
    private static partial Regex MinimalApiVerb();

    [GeneratedRegex(@"^\s*using\s+(Microsoft\.EntityFrameworkCore|Npgsql)\b", RegexOptions.Multiline)]
    private static partial Regex DatabaseUsing();

    [GeneratedRegex(@"\[Http(Get|Post|Put|Patch|Delete)\b")]
    private static partial Regex ActionAttribute();

    [GeneratedRegex(@"\bclass\s+\w+")]
    private static partial Regex ClassDeclaration();

    [Test]
    public async Task The_web_project_has_source_files_to_check()
    {
        await Assert.That(WebSources()).IsNotEmpty().Because("no source found under src/KungFood.Web; the rules below would pass vacuously.");
        await Assert.That(ControllerSources()).IsNotEmpty().Because("src/KungFood.Web/Controllers holds no controller.");
        await Assert.That(Actions().Count).IsGreaterThan(0).Because("no action method found; the response rule would pass vacuously.");
    }

    [Test]
    public async Task The_web_project_declares_no_minimal_api_endpoints()
    {
        var offenders = WebSources().Where(f => MinimalApiVerb().IsMatch(File.ReadAllText(f))).Select(Relative);

        await Assert.That(offenders).IsEmpty().Because(
            "HTTP endpoints are controllers in src/KungFood.Web/Controllers. Remove the MapGet/MapPost/MapPut/MapPatch/MapDelete/MapMethods call.");
    }

    [Test]
    public async Task Every_controller_is_a_sealed_ControllerBase_marked_ApiController()
    {
        var offenders = ControllerSources().Where(f =>
        {
            var text = File.ReadAllText(f);
            return !Regex.IsMatch(text, @"\bsealed\s+class\s+\w+\s*(\([^)]*\))?\s*:\s*ControllerBase\b")
                || !text.Contains("[ApiController]")
                || ClassDeclaration().Count(text) != 1;
        }).Select(Relative);

        await Assert.That(offenders).IsEmpty().Because(
            "each file in Controllers declares one `sealed class XController(...) : ControllerBase` carrying [ApiController].");
    }

    [Test]
    public async Task Every_action_declares_the_responses_it_gives()
    {
        var offenders = Actions().Where(a => !a.Attributes.Contains("[ProducesResponseType")).Select(a => $"{Relative(a.File)}: {a.Signature}");

        await Assert.That(offenders).IsEmpty().Because(
            "an action needs at least one [ProducesResponseType<T>(StatusCodes.StatusXXX)] so the OpenAPI document says what it returns.");
    }

    [Test]
    public async Task The_web_project_never_names_the_database()
    {
        var offenders = WebSources().Where(f => DatabaseUsing().IsMatch(File.ReadAllText(f))).Select(Relative);

        await Assert.That(offenders).IsEmpty().Because(
            "KungFood.Web sends messages through the bus; Entity Framework Core and Npgsql belong to infrastructure.");
    }

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert.That(MinimalApiVerb().IsMatch("app.MapGet(\"/x\", () => 1);")).IsTrue();
        await Assert.That(MinimalApiVerb().IsMatch("app.MapControllers();")).IsFalse();
        await Assert.That(DatabaseUsing().IsMatch("using Npgsql;")).IsTrue();
        await Assert.That(DatabaseUsing().IsMatch("using Microsoft.EntityFrameworkCore.Design;")).IsTrue();
        await Assert.That(ActionAttribute().IsMatch("[HttpGet(Name = \"X\")]")).IsTrue();
    }

    private static IReadOnlyList<string> WebSources() =>
        [.. Directory.EnumerateFiles(WebDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Order()];

    private static IReadOnlyList<string> ControllerSources() =>
        [.. WebSources().Where(f => Path.GetDirectoryName(f) == Path.Combine(WebDirectory, "Controllers"))];

    // An action's attribute stack: the contiguous attribute and doc lines around its [Http...] attribute.
    private static List<(string File, string Signature, string Attributes)> Actions()
    {
        var actions = new List<(string, string, string)>();
        foreach (var file in ControllerSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!ActionAttribute().IsMatch(lines[i]))
                    continue;

                var start = i;
                while (start > 0 && IsAttributeOrDoc(lines[start - 1]))
                    start--;
                var end = i;
                while (end + 1 < lines.Length && lines[end + 1].TrimStart().StartsWith('['))
                    end++;

                var attributes = string.Join('\n', lines[start..(end + 1)]);
                var signature = end + 1 < lines.Length ? lines[end + 1].Trim() : lines[i].Trim();
                actions.Add((file, signature, attributes));
            }
        }
        return actions;
    }

    private static bool IsAttributeOrDoc(string line)
    {
        var trimmed = line.TrimStart();
        return trimmed.StartsWith('[') || trimmed.StartsWith("///");
    }

    private static string Relative(string path) => Path.GetRelativePath(SourceTree.Root, path);
}
