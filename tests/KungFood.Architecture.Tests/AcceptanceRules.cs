namespace KungFood.Architecture.Tests;

public class AcceptanceRules
{
    private static readonly string[] OffLimits =
    [
        "Npgsql",
        "Microsoft.EntityFrameworkCore",
        "KungFood.DataSources",
        "KungFood.Domain",
        "KungFood.Application",
        "KungFood.Interactors",
    ];

    [Test]
    public async Task The_acceptance_tests_reference_only_the_AppHost()
    {
        await Assert
            .That(SourceTree.ProjectReferences("Acceptance", "tests"))
            .IsEquivalentTo(["AppHost"])
            .Because(
                "The browser drives the system the AppHost starts. It needs no other project of ours."
            );
    }

    [Test]
    public async Task The_acceptance_tests_see_the_system_only_through_the_browser()
    {
        var files = SourceTree.CSharpFiles("tests/KungFood.Acceptance");

        await Assert.That(files).IsNotEmpty();
        await Assert
            .That(
                files
                    .Where(f => OffLimits.Any(name => f.Text.Contains($"using {name}")))
                    .Select(f => f.Path)
            )
            .IsEmpty()
            .Because(
                "An acceptance journey does what a person does and reads what a person sees. It never reaches into the database or the code behind the screens."
            );
    }
}
