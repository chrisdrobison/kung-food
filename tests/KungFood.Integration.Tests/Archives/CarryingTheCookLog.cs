using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Archives;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Integration.Tests.CookLog;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

public class CarryingTheCookLog
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly DateOnly Earlier = new(2026, 11, 20);

    /// <summary>Seeds a pie cooked twice and a second household to restore into.</summary>
    private async Task<(SamsArchive Sam, string LogPath)> StartAsync()
    {
        var sam = await SamsArchive.StartAsync(App);
        var ana = await App.AddEater(sam.Sam, "Ana");
        var bo = await App.AddEater(sam.Sam, "Bo");
        await App.RecordSuccessfullyAsync(
            sam.Sam,
            sam.Pie,
            CreateCookLogDraft(
                Earlier,
                "Doubled for the party",
                3,
                2,
                CreateVerdictDraft(ana.Id, Verdict.Loved, "More cinnamon"),
                CreateVerdictDraft(bo.Id, Verdict.Refused)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam.Sam,
            sam.Pie,
            CreateCookLogDraft(CookLogScenes.Today)
        );
        await App.AddEater(sam.Lee, "ANA");
        var withLog = await App.Download(sam.Sam);
        return (
            sam with
            {
                Original = withLog,
                Zip = ArchiveFiles.Zip(withLog),
            },
            withLog.Paths.Single(p => p.StartsWith("cooklog/"))
        );
    }

    [Test]
    public async Task The_archive_holds_each_entry_with_its_exact_scale_and_the_eaters_names_and_counts_them()
    {
        var (sam, logPath) = await StartAsync();

        var file = sam.Original.ReadJson(logPath);

        await Assert.That(sam.Original.Paths.Count(p => p.StartsWith("cooklog/"))).IsEqualTo(1);
        var entries = file.GetProperty("entries");
        await Assert.That(entries.GetArrayLength()).IsEqualTo(2);
        var first = entries[0];
        await Assert.That(first.GetProperty("cookedOn").GetString()).IsEqualTo("2026-11-20");
        await Assert
            .That(first.GetProperty("scale").GetProperty("numerator").GetInt32())
            .IsEqualTo(3);
        await Assert
            .That(first.GetProperty("scale").GetProperty("denominator").GetInt32())
            .IsEqualTo(2);
        await Assert.That(first.GetProperty("note").GetString()).IsEqualTo("Doubled for the party");
        await Assert
            .That(first.GetProperty("verdicts")[0].GetProperty("eater").GetString())
            .IsEqualTo("Ana");
        await Assert
            .That(first.GetProperty("verdicts")[0].GetProperty("verdict").GetString())
            .IsEqualTo("Loved");
        await Assert.That(entries[1].TryGetProperty("note", out _)).IsFalse();
        await Assert
            .That(
                sam.Original.ReadJson("manifest.json")
                    .GetProperty("counts")
                    .GetProperty("cookLogEntries")
                    .GetInt32()
            )
            .IsEqualTo(2);
        await Assert.That(sam.Original.ReadText("README.txt")).Contains("cooklog/");
    }

    [Test]
    public async Task Restore_adds_the_entries_and_keeps_a_verdict_only_for_an_eater_of_that_name_without_making_one()
    {
        var (sam, _) = await StartAsync();

        var restore = await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        await Assert.That(restore.Summary!.Unreadable).IsEmpty();
        var pie = await App.Read(
            sam.Lee,
            (await App.ListRecipesAsync(sam.Lee)).Single(r => r.Title.StartsWith("Grand")).Id
        );
        var entries = await App.ListCookLogAsync(sam.Lee, pie);
        await Assert.That(entries.Count).IsEqualTo(2);
        var party = entries.Single(e => e.CookedOn == Earlier);
        await Assert.That(party.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(party.Note).IsEqualTo("Doubled for the party");
        await Assert.That(party.RecordedBy).IsEqualTo(sam.Lee.AccountId);
        var eaters = (await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Lee))).Value;
        var ana = eaters.Single(e => e.Name == "ANA");
        var verdict = party.Verdicts.Single();
        await Assert.That(verdict.EaterId).IsEqualTo(ana.Id);
        await Assert.That(verdict.EaterName).IsEqualTo("ANA");
        await Assert.That(verdict.Verdict).IsEqualTo(Verdict.Loved);
        await Assert.That(verdict.Note).IsEqualTo("More cinnamon");
        await Assert.That(eaters.Select(e => e.Name)).DoesNotContain("Bo");
        await Assert
            .That(entries.Single(e => e.CookedOn == CookLogScenes.Today).Verdicts)
            .IsEmpty();
    }

    [Test]
    public async Task A_recipe_the_household_already_has_gets_no_entries_and_bringing_the_archive_in_twice_adds_them_once()
    {
        var (sam, _) = await StartAsync();
        await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        var second = await App.BringInArchiveAsync(sam.Lee, sam.Zip);

        await Assert.That(second.Summary!.AlreadyHere).IsEqualTo(2);
        var pie = await App.Read(
            sam.Lee,
            (await App.ListRecipesAsync(sam.Lee)).Single(r => r.Title.StartsWith("Grand")).Id
        );
        await Assert.That((await App.ListCookLogAsync(sam.Lee, pie)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task An_archive_without_a_cook_log_still_comes_in()
    {
        var (sam, _) = await StartAsync();

        var restore = await App.BringInArchiveAsync(
            sam.Lee,
            sam.ZipWithChanges(without: p => p.StartsWith("cooklog/"))
        );

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        var pie = await App.Read(
            sam.Lee,
            (await App.ListRecipesAsync(sam.Lee)).Single(r => r.Title.StartsWith("Grand")).Id
        );
        await Assert.That(await App.ListCookLogAsync(sam.Lee, pie)).IsEmpty();
    }

    [Test]
    public async Task A_cook_log_file_that_cannot_be_read_is_named_and_its_recipe_still_comes_in()
    {
        var (sam, logPath) = await StartAsync();
        var broken = sam.ZipWithChanges(
            changing: (path, bytes) =>
                path.StartsWith("cooklog/") ? ArchiveFiles.EncodeUtf8("{ not json") : bytes
        );

        var restore = await App.BringInArchiveAsync(sam.Lee, broken);

        await Assert.That(restore.Summary!.Added).IsEqualTo(2);
        await Assert.That(restore.Summary.Unreadable.Select(u => u.File)).IsEquivalentTo([logPath]);
    }
}
