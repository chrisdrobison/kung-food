namespace KungFood.Architecture.Tests;

public class DependencyRules
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Kitchen"] = [],
        ["Domain"] = ["Kitchen"],
        ["Contracts"] = [],
        ["Application"] = ["Domain", "Kitchen", "Contracts"],
        ["Infrastructure"] = ["Application", "Domain", "Kitchen"],
        ["ServiceDefaults"] = [],
        ["Migrator"] = ["Infrastructure", "ServiceDefaults"],
        ["Web"] = ["Application", "Infrastructure", "Contracts", "ServiceDefaults"],
        ["AppHost"] = [],
    };

    private static readonly string[] InfrastructurePackages =
        ["Wolverine", "WolverineFx", "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore", "Aspire"];

    public static IEnumerable<string> ProjectNames() => Allowed.Keys;

    [Test]
    public async Task Every_source_project_has_a_dependency_rule()
    {
        await Assert.That(SourceTree.Projects()).IsEquivalentTo(Allowed.Keys.Order());
    }

    [Test]
    [MethodDataSource(nameof(ProjectNames))]
    public async Task A_project_references_only_the_projects_inside_it(string project)
    {
        var forbidden = SourceTree.ProjectReferences(project).Except(Allowed[project]);

        await Assert.That(forbidden).IsEmpty();
    }

    [Test]
    [Arguments("Domain")]
    [Arguments("Kitchen")]
    public async Task The_core_resolves_no_messaging_database_or_web_packages(string project)
    {
        var forbidden = SourceTree.ResolvedPackages(project)
            .Where(p => InfrastructurePackages.Any(f => p == f || p.StartsWith(f + ".", StringComparison.OrdinalIgnoreCase)));

        await Assert.That(forbidden).IsEmpty();
    }
}
