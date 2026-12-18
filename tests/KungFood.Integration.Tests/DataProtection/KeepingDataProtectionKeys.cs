using KungFood.Application.DataProtection;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.DataProtection;

// The table is shared with the running API, which keeps its own keys there, so each test looks only for the names it made.
public class KeepingDataProtectionKeys
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_kept_key_is_listed_once_and_keeping_its_name_again_changes_nothing()
    {
        var name = NewName();

        await App.Send(new KeepDataProtectionKey(name, Element(name, "first")));
        await App.Send(new KeepDataProtectionKey(name, Element(name, "second")));
        var kept = await App.Send<KeptDataProtectionKeys>(new ListDataProtectionKeys());

        await Assert
            .That(kept.Elements.Where(e => e.Contains(name)))
            .IsEquivalentTo([Element(name, "first")]);
    }

    [Test]
    public async Task Keys_are_listed_oldest_first()
    {
        var older = NewName();
        var newer = NewName();

        App.Clock.Set(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        await App.Send(new KeepDataProtectionKey(newer, Element(newer, "sealed")));
        App.Clock.Set(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        await App.Send(new KeepDataProtectionKey(older, Element(older, "sealed")));
        var kept = await App.Send<KeptDataProtectionKeys>(new ListDataProtectionKeys());

        await Assert
            .That(kept.Elements.Where(e => e.Contains(older) || e.Contains(newer)))
            .IsEquivalentTo(
                [Element(older, "sealed"), Element(newer, "sealed")],
                CollectionOrdering.Matching
            );
    }

    private static string NewName() => $"key-{Guid.NewGuid()}";

    private static string Element(string name, string sealedValue) =>
        $"<key id=\"{name}\"><sealed>{sealedValue}</sealed></key>";
}
