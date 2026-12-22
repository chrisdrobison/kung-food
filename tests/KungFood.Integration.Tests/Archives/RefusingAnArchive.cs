using FluentResults;
using KungFood.Application.Archives;
using KungFood.Domain.Archives;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Archives;

public class RefusingAnArchive
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static byte[] Toast =>
        ArchiveFiles.EncodeUtf8(ExportFixtures.ReadExpectedFile("handwritten-toast.jsonld"));

    private static byte[] CreateValidArchive() =>
        ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            ("recipes/toast-1.jsonld", Toast)
        );

    private async Task AssertRefusedAsync(byte[] upload, ArchiveProblem problem)
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.StartRestoreAsync(sam, upload);

        await Assert.That(started.IsFailed).IsTrue();
        await Assert.That(started.Errors[0]).IsTypeOf<ArchiveRefused>();
        await Assert.That(((ArchiveRefused)started.Errors[0]).Problem).IsEqualTo(problem);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        await Assert
            .That(await App.Send<IReadOnlyList<ArchiveRestore>>(new ListArchiveRestores(sam)))
            .IsEmpty();
        await Assert.That(await App.ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public Task An_empty_upload_is_refused() => AssertRefusedAsync([], ArchiveProblem.Empty);

    [Test]
    public Task A_file_that_is_not_a_zip_is_refused() =>
        AssertRefusedAsync(
            ArchiveFiles.EncodeUtf8("a recipe in plain text"),
            ArchiveProblem.NotAZip
        );

    [Test]
    public Task A_zip_that_is_cut_short_is_refused()
    {
        var zip = CreateValidArchive();
        return AssertRefusedAsync(zip[..(zip.Length / 2)], ArchiveProblem.NotAZip);
    }

    [Test]
    public Task A_zip_with_no_manifest_is_not_a_Kung_Food_archive() =>
        AssertRefusedAsync(
            ArchiveFiles.Zip(("recipes/toast-1.jsonld", Toast)),
            ArchiveProblem.NotAKungFoodArchive
        );

    [Test]
    [Arguments("not json")]
    [Arguments("[]")]
    [Arguments("""{"formatVersion":2,"counts":{}}""")]
    [Arguments("""{"formatVersion":1}""")]
    [Arguments("""{"counts":{}}""")]
    public Task A_manifest_that_is_not_a_version_1_manifest_is_refused(string manifest) =>
        AssertRefusedAsync(
            ArchiveFiles.Zip(
                ("manifest.json", ArchiveFiles.EncodeUtf8(manifest)),
                ("recipes/toast-1.jsonld", Toast)
            ),
            ArchiveProblem.NotAKungFoodArchive
        );

    [Test]
    [NotInParallel("archive-sizes")]
    public Task An_upload_over_the_size_cap_is_refused() =>
        AssertRefusedAsync(new byte[ArchiveRules.UploadMaxBytes + 1], ArchiveProblem.TooLarge);

    [Test]
    public Task A_zip_with_more_entries_than_the_cap_is_refused() =>
        AssertRefusedAsync(
            ArchiveFiles.Zip([
                ("manifest.json", ArchiveFiles.Manifest),
                .. Enumerable
                    .Range(0, ArchiveRules.EntryCountMax)
                    .Select(n => ($"versions/x/{n}.json", (byte[])[1])),
            ]),
            ArchiveProblem.TooManyEntries
        );

    [Test]
    [NotInParallel("archive-sizes")]
    public Task An_entry_larger_than_the_per_entry_cap_is_refused() =>
        AssertRefusedAsync(
            ArchiveFiles.Zip(
                ("manifest.json", ArchiveFiles.Manifest),
                ("photos/big.jpg", new byte[ArchiveRules.EntryMaxBytes + 1])
            ),
            ArchiveProblem.EntryTooLarge
        );

    [Test]
    [NotInParallel("archive-sizes")]
    public Task Entries_larger_together_than_the_total_cap_are_refused() =>
        AssertRefusedAsync(
            ArchiveFiles.Zip([
                ("manifest.json", ArchiveFiles.Manifest),
                .. Enumerable
                    .Range(0, 14)
                    .Select(n => ($"versions/x/{n}.json", new byte[19 * 1024 * 1024])),
            ]),
            ArchiveProblem.TooMuchData
        );

    [Test]
    [Arguments("../evil.jsonld")]
    [Arguments("recipes/../../evil.jsonld")]
    [Arguments("/etc/passwd")]
    [Arguments("recipes\\toast.jsonld")]
    [Arguments("C:/Users/sam/toast.jsonld")]
    [Arguments("recipes/toast\u0001.jsonld")]
    public Task An_entry_whose_path_leaves_the_archive_is_refused_even_when_the_layout_would_not_read_it(
        string name
    ) =>
        AssertRefusedAsync(
            ArchiveFiles.Zip(("manifest.json", ArchiveFiles.Manifest), (name, [1])),
            ArchiveProblem.UnsafeEntryName
        );

    [Test]
    [Arguments("manifest.json")]
    [Arguments("cookbooks.json")]
    [Arguments("recipes/toast-1.jsonld")]
    [Arguments("photos/toast-1.jpg")]
    public Task Two_entries_of_the_layout_with_one_name_are_refused(string name) =>
        AssertRefusedAsync(
            ArchiveFiles.Zip(("manifest.json", ArchiveFiles.Manifest), (name, [1]), (name, [2])),
            ArchiveProblem.DuplicateEntry
        );

    [Test]
    public async Task An_entry_that_unpacks_to_far_more_than_it_claims_to_be_is_refused_before_anything_is_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var bomb = ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            ("recipes/toast-1.jsonld", Toast),
            ("recipes/bomb.jsonld", new byte[3 * 1024 * 1024])
        );

        var restore = await App.BringInArchiveAsync(sam, bomb);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Failed);
        await Assert.That(restore.Failure).IsEqualTo(ArchiveProblem.TooCompressed);
        await Assert.That(restore.Summary).IsNull();
        await Assert.That(restore.Blob).IsNull();
        await Assert.That(await App.ListRecipesAsync(sam)).IsEmpty();
        await Eventually.MustHoldAsync(
            () => Task.FromResult(App.Blobs.CountHeldBlobs(sam.HouseholdId) == 0),
            "the upload to be removed"
        );
    }

    [Test]
    public async Task A_finished_restore_is_not_run_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var done = await App.BringInArchiveAsync(sam, CreateValidArchive());

        await App.Send(new RunArchiveRestore(sam, done.Id));

        var read = (
            await App.Send<Result<ArchiveRestore>>(new GetArchiveRestore(sam, done.Id))
        ).Value;
        await Assert.That(read.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(read.FinishedAt).IsEqualTo(done.FinishedAt);
        await Assert.That(read.Summary!.Added).IsEqualTo(1);
        await Assert.That(read.Summary.AlreadyHere).IsEqualTo(0);
        await Assert.That((await App.ListRecipesAsync(sam)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_restore_of_another_household_is_not_run_by_this_one()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        var started = await App.StartRestoreAsync(sam, CreateValidArchive());
        await App.WaitUntilSettledAsync(sam, started.Value.Id);

        await App.Send(new RunArchiveRestore(lee, started.Value.Id));

        await Assert.That(await App.ListRecipesAsync(lee)).IsEmpty();
    }
}
