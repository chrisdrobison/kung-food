using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

// A household with two recipes and a photo, its Download everything zip, and a second household to bring it into.
internal sealed record SamsArchive(
    Caller Sam,
    Caller Lee,
    Recipe Pie,
    Recipe Toast,
    byte[] Picture,
    Archived Original,
    byte[] Zip
)
{
    public static async Task<SamsArchive> StartAsync(UseCaseSystem app)
    {
        var (sam, lee) = await app.TwoHouseholdsAsync();
        app.Clock.Set(Today);
        var pie = ExportFixtures.ImportedApplePie(ExportFixtures.OwnIds());
        var toast = ExportFixtures.HandwrittenToast(ExportFixtures.OwnIds());
        await app.Keep(sam, pie);
        await app.Keep(sam, toast);
        var picture = Pictures.Png(400, 300);
        await app.Photograph(sam, pie, picture);
        var original = await app.Download(sam);
        return new SamsArchive(sam, lee, pie, toast, picture, original, ArchiveFiles.Zip(original));
    }

    // The archive's own entries, with those that a test changes or adds.
    public byte[] Zipped(
        Func<string, bool>? without = null,
        Func<string, byte[], byte[]>? changing = null,
        params (string Path, byte[] Bytes)[] added
    ) =>
        ArchiveFiles.Zip([
            .. Original
                .Paths.Where(p => without?.Invoke(p) != true)
                .Select(p =>
                    (p, changing is null ? Original.Bytes(p) : changing(p, Original.Bytes(p)))
                ),
            .. added,
        ]);
}
