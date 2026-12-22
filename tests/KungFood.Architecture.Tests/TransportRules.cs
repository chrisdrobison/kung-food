using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>The HTTP transport is controllers whose actions declare every response.</summary>
public partial class TransportRules
{
    private static readonly string WebDirectory = Path.Combine(
        SourceTree.Root,
        "src",
        "KungFood.Web"
    );

    [GeneratedRegex(@"\bMap(Get|Post|Put|Patch|Delete|Methods)\b")]
    private static partial Regex MatchMinimalApiVerb();

    [GeneratedRegex(
        @"^\s*using\s+(Microsoft\.EntityFrameworkCore|Npgsql)\b",
        RegexOptions.Multiline
    )]
    private static partial Regex MatchDatabaseUsing();

    [GeneratedRegex(@"\[Http(Get|Post|Put|Patch|Delete)\b")]
    private static partial Regex MatchActionAttribute();

    [GeneratedRegex(@"\bclass\s+\w+")]
    private static partial Regex MatchClassDeclaration();

    [Test]
    public async Task The_web_project_has_source_files_to_check()
    {
        await Assert
            .That(ReadWebSources())
            .IsNotEmpty()
            .Because(
                "no source found under src/KungFood.Web; the rules below would pass vacuously."
            );
        await Assert
            .That(ReadControllerSources())
            .IsNotEmpty()
            .Because("src/KungFood.Web/Controllers holds no controller.");
        await Assert
            .That(ListActions().Count)
            .IsGreaterThan(0)
            .Because("no action method found; the response rule would pass vacuously.");
    }

    [Test]
    public async Task The_web_project_declares_no_minimal_api_endpoints()
    {
        var offenders = ReadWebSources()
            .Where(f => MatchMinimalApiVerb().IsMatch(File.ReadAllText(f)))
            .Select(GetRelativePath);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "HTTP endpoints are controllers in src/KungFood.Web/Controllers. Remove the MapGet/MapPost/MapPut/MapPatch/MapDelete/MapMethods call."
            );
    }

    [Test]
    public async Task Every_controller_is_a_sealed_ControllerBase_marked_ApiController()
    {
        var offenders = ReadControllerSources()
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return !Regex.IsMatch(
                        text,
                        @"\bsealed\s+class\s+\w+\s*(\([^)]*\))?\s*:\s*ControllerBase\b"
                    )
                    || !text.Contains("[ApiController]")
                    || MatchClassDeclaration().Count(text) != 1;
            })
            .Select(GetRelativePath);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "each file in Controllers declares one `sealed class XController(...) : ControllerBase` carrying [ApiController]."
            );
    }

    [Test]
    public async Task Every_action_declares_the_responses_it_gives()
    {
        var offenders = ListActions()
            .Where(a => !a.Attributes.Contains("[ProducesResponseType"))
            .Select(a => $"{GetRelativePath(a.File)}: {a.Signature}");

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "an action needs at least one [ProducesResponseType<T>(StatusCodes.StatusXXX)] so the OpenAPI document says what it returns."
            );
    }

    [Test]
    public async Task Every_action_in_a_household_route_carries_the_HouseholdMember_policy()
    {
        var offenders = ListActions()
            .Where(a => TakesHouseholdId(a.Signature) && !CarriesPolicy(a.Attributes, a.File))
            .Select(a => $"{GetRelativePath(a.File)}: {a.Signature}");

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "an action with a householdId parameter needs [Authorize(Policy = HouseholdMemberPolicy.Name)], on the action or its controller."
            );
    }

    [Test]
    public async Task Every_action_names_a_policy_or_allows_anonymous()
    {
        var offenders = ListActions()
            .Where(a => !DeclaresAccess(a.Attributes, a.File))
            .Select(a => $"{GetRelativePath(a.File)}: {a.Signature}");

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "an action needs [Authorize(Policy = ...)] or [AllowAnonymous], on the action or its controller."
            );
    }

    [Test]
    public async Task No_controller_resolves_the_caller_itself()
    {
        var offenders = ReadControllerSources()
            .Where(f => ResolvesCaller(File.ReadAllText(f)))
            .Select(GetRelativePath);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "only the HouseholdMember policy handler sends ResolveCaller; a controller reads HttpContext.Caller()."
            );
    }

    [Test]
    public async Task The_policy_rules_flag_a_sample_offender()
    {
        await Assert
            .That(
                TakesHouseholdId(
                    "public async Task<ActionResult> Get(Guid householdId, CancellationToken token)"
                )
            )
            .IsTrue();
        await Assert
            .That(TakesHouseholdId("public async Task<ActionResult> List(CancellationToken token)"))
            .IsFalse();
        await Assert
            .That(
                CarriesPolicy(
                    "[HttpGet(\"{householdId:guid}\")]",
                    "sealed class X : ControllerBase"
                )
            )
            .IsFalse();
        await Assert
            .That(
                CarriesPolicy(
                    "[HttpGet]\n[Authorize(Policy = HouseholdMemberPolicy.Name)]",
                    "sealed class X : ControllerBase"
                )
            )
            .IsTrue();
        await Assert
            .That(
                CarriesPolicy(
                    "[HttpGet]",
                    "[Authorize(Policy = HouseholdMemberPolicy.Name)]\nsealed class X : ControllerBase"
                )
            )
            .IsTrue();
        await Assert.That(DeclaresAccess("[HttpGet]", "sealed class X : ControllerBase")).IsFalse();
        await Assert
            .That(DeclaresAccess("[HttpGet]\n[Authorize]", "sealed class X : ControllerBase"))
            .IsFalse();
        await Assert
            .That(DeclaresAccess("[HttpGet]\n[AllowAnonymous]", "sealed class X : ControllerBase"))
            .IsTrue();
        await Assert
            .That(
                DeclaresAccess(
                    "[HttpGet]",
                    "[Authorize(Policy = SignedInPolicy.Name)]\nsealed class X : ControllerBase"
                )
            )
            .IsTrue();
        await Assert
            .That(
                ResolvesCaller(
                    "await bus.InvokeAsync<Result<Caller>>(new ResolveCaller(a, h), ct);"
                )
            )
            .IsTrue();
        await Assert.That(ResolvesCaller("new GetHousehold(caller)")).IsFalse();
    }

    [Test]
    public async Task The_web_project_never_names_the_database()
    {
        var offenders = ReadWebSources()
            .Where(f => MatchDatabaseUsing().IsMatch(File.ReadAllText(f)))
            .Select(GetRelativePath);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "KungFood.Web sends messages through the bus; Entity Framework Core and Npgsql belong to infrastructure."
            );
    }

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert.That(MatchMinimalApiVerb().IsMatch("app.MapGet(\"/x\", () => 1);")).IsTrue();
        await Assert.That(MatchMinimalApiVerb().IsMatch("app.MapControllers();")).IsFalse();
        await Assert.That(MatchDatabaseUsing().IsMatch("using Npgsql;")).IsTrue();
        await Assert
            .That(MatchDatabaseUsing().IsMatch("using Microsoft.EntityFrameworkCore.Design;"))
            .IsTrue();
        await Assert.That(MatchActionAttribute().IsMatch("[HttpGet(Name = \"X\")]")).IsTrue();
    }

    private static bool TakesHouseholdId(string signature) =>
        Regex.IsMatch(signature, @"\bhouseholdId\b");

    private static bool ResolvesCaller(string text) => Regex.IsMatch(text, @"\bResolveCaller\b");

    private static bool CarriesPolicy(string actionAttributes, string fileOrClassText) =>
        (actionAttributes + ExtractClassAttributes(fileOrClassText)).Contains(
            "HouseholdMemberPolicy.Name"
        );

    private static bool DeclaresAccess(string actionAttributes, string fileOrClassText) =>
        Regex.IsMatch(
            actionAttributes + ExtractClassAttributes(fileOrClassText),
            @"\[Authorize\(Policy = |\[AllowAnonymous\]"
        );

    /// <summary>Gets the controller's attributes: the text before the class keyword.</summary>
    private static string ExtractClassAttributes(string fileOrClassText)
    {
        var text = File.Exists(fileOrClassText)
            ? File.ReadAllText(fileOrClassText)
            : fileOrClassText;
        return text[..Math.Max(0, text.IndexOf("sealed class", StringComparison.Ordinal))];
    }

    private static IReadOnlyList<string> ReadWebSources() =>
        [
            .. Directory
                .EnumerateFiles(WebDirectory, "*.cs", SearchOption.AllDirectories)
                .Where(f =>
                    !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                    && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                )
                .Order(),
        ];

    private static IReadOnlyList<string> ReadControllerSources() =>
        [
            .. ReadWebSources()
                .Where(f => Path.GetDirectoryName(f) == Path.Combine(WebDirectory, "Controllers")),
        ];

    /// <summary>Reads each action with the attribute and doc lines around its [Http...] attribute.</summary>
    private static List<(string File, string Signature, string Attributes)> ListActions()
    {
        var actions = new List<(string, string, string)>();
        foreach (var file in ReadControllerSources())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!MatchActionAttribute().IsMatch(lines[i]))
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

    private static string GetRelativePath(string path) =>
        Path.GetRelativePath(SourceTree.Root, path);
}
