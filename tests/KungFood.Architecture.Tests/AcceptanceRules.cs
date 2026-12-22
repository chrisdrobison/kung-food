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
    public async Task The_acceptance_tests_reference_only_the_AppHost_and_the_stand_ins()
    {
        await Assert
            .That(SourceTree.ReadProjectReferences("Acceptance", "tests"))
            .IsEquivalentTo(["AppHost", "StandIns"])
            .Because(
                "The browser drives the system the AppHost starts, and the stand-in provider plays the outside world beside it. It needs no other project of ours."
            );
    }

    [Test]
    public async Task The_stand_ins_reference_no_project_of_ours()
    {
        await Assert
            .That(SourceTree.ReadProjectReferences("StandIns", "tests"))
            .IsEmpty()
            .Because(
                "A stand-in plays something outside the system, such as Google. If it could name our code, a tier that uses it would reach into the system."
            );
    }

    [Test]
    public async Task The_acceptance_tests_see_the_system_only_through_the_browser()
    {
        var files = SourceTree.ReadCSharpFiles("tests/KungFood.Acceptance");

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
