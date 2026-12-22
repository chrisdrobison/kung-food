using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

/// <summary>Keeps ASP.NET Core Identity in the transport, and storage behind the bus.</summary>
public partial class IdentityBoundaryRules
{
    private const string Web = "src/KungFood.Web/";
    private const string Composition = "src/KungFood.Web/Program.cs";

    [GeneratedRegex(@"\bKungFood\.DataSources\b")]
    private static partial Regex MatchDataSourceName();

    [GeneratedRegex(
        @"^\s*(global\s+)?using\s+(static\s+)?Microsoft\.AspNetCore\.Identity\b",
        RegexOptions.Multiline
    )]
    private static partial Regex MatchIdentityUsing();

    [Test]
    public async Task The_scans_have_files_and_projects_to_look_at()
    {
        var program = SourceTree.ReadCSharpFiles("src").SingleOrDefault(f => f.Path == Composition);

        await Assert
            .That(ReadWebSources())
            .IsNotEmpty()
            .Because($"no source found under {Web}; the rules below would pass vacuously.");
        await Assert
            .That(program)
            .IsNotNull()
            .Because($"{Composition} is the composition root and should exist.");
        await Assert
            .That(MatchDataSourceName().IsMatch(program!.Text))
            .IsTrue()
            .Because(
                $"{Composition} wires the data source in, so the detector must see it; otherwise it detects nothing."
            );
        await Assert
            .That(
                SourceTree
                    .ReadCSharpFiles("src")
                    .Any(f =>
                        f.Path.StartsWith(Web, StringComparison.Ordinal)
                        && MatchIdentityUsing().IsMatch(f.Text)
                    )
            )
            .IsTrue()
            .Because(
                "KungFood.Web uses Identity, so the using detector must see it; otherwise it detects nothing."
            );
        await Assert.That(ListOtherProjects()).IsNotEmpty();
    }

    [Test]
    public async Task Only_the_composition_root_names_a_data_source_in_the_web_project()
    {
        var offenders = ReadWebSources()
            .Where(f => f.Path != Composition && MatchDataSourceName().IsMatch(f.Text))
            .Select(f => f.Path);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                $"Only {Composition} may name KungFood.DataSources; a controller or an Identity store sends a message over the bus instead."
            );
    }

    [Test]
    public async Task The_web_project_has_no_project_reference_to_Repositories()
    {
        await Assert
            .That(SourceTree.ReadProjectReferences("Web"))
            .DoesNotContain("Repositories")
            .Because(
                "Transports send commands and queries through the bus; ports belong to Interactors and data sources."
            );
    }

    [Test]
    public async Task No_project_below_the_web_project_resolves_an_Identity_package()
    {
        var offenders = ListOtherProjects()
            .SelectMany(project =>
                SourceTree
                    .ReadResolvedPackages(project)
                    .Where(p =>
                        p.Contains("Identity", StringComparison.OrdinalIgnoreCase)
                        // The token library OpenIddict's stores bring is not ASP.NET Core Identity.
                        && !p.StartsWith("Microsoft.IdentityModel.", StringComparison.Ordinal)
                    )
                    .Select(p => $"{project} resolves {p}")
            );

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "ASP.NET Core Identity belongs to KungFood.Web only. A data source keeps its own tables and maps them to Domain types."
            );
    }

    [Test]
    public async Task No_source_outside_the_web_project_uses_ASP_NET_Core_Identity()
    {
        var offenders = SourceTree
            .ReadCSharpFiles("src", "tests")
            .Where(f =>
                !f.Path.StartsWith(Web, StringComparison.Ordinal)
                && MatchIdentityUsing().IsMatch(f.Text)
            )
            .Select(f => f.Path);

        await Assert
            .That(offenders)
            .IsEmpty()
            .Because(
                "Identity types stay in src/KungFood.Web/Auth; nothing below the transport may name them."
            );
    }

    [Test]
    public async Task The_detectors_recognise_what_they_look_for()
    {
        await Assert
            .That(MatchDataSourceName().IsMatch("using KungFood.DataSources.Postgres.Accounts;"))
            .IsTrue();
        await Assert
            .That(MatchDataSourceName().IsMatch("using KungFood.Domain.Accounts;"))
            .IsFalse();
        await Assert
            .That(MatchIdentityUsing().IsMatch("using Microsoft.AspNetCore.Identity;"))
            .IsTrue();
        await Assert
            .That(MatchIdentityUsing().IsMatch("using Microsoft.AspNetCore.Identity.UI;"))
            .IsTrue();
        await Assert
            .That(MatchIdentityUsing().IsMatch("using Microsoft.AspNetCore.Mvc;"))
            .IsFalse();
    }

    private static IReadOnlyList<SourceFile> ReadWebSources() =>
        [
            .. SourceTree
                .ReadCSharpFiles("src")
                .Where(f => f.Path.StartsWith(Web, StringComparison.Ordinal)),
        ];

    private static IReadOnlyList<string> ListOtherProjects() =>
        [.. SourceTree.ListProjects().Where(p => p != "Web")];
}
