using KungFood.Application.DataProtection;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.DataProtection;

/// <summary>Storing and listing data protection keys.</summary>
public class KeepingDataProtectionKeys
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_kept_key_is_listed_once_and_keeping_its_name_again_changes_nothing()
    {
        var name = CreateKeyName();

        await App.Send(new KeepDataProtectionKey(name, CreateKeyXml(name, "first")));
        await App.Send(new KeepDataProtectionKey(name, CreateKeyXml(name, "second")));
        var kept = await App.Send<KeptDataProtectionKeys>(new ListDataProtectionKeys());

        await Assert
            .That(kept.Elements.Where(e => e.Contains(name)))
            .IsEquivalentTo([CreateKeyXml(name, "first")]);
    }

    [Test]
    public async Task Keys_are_listed_oldest_first()
    {
        var older = CreateKeyName();
        var newer = CreateKeyName();

        App.Clock.Set(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        await App.Send(new KeepDataProtectionKey(newer, CreateKeyXml(newer, "sealed")));
        App.Clock.Set(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        await App.Send(new KeepDataProtectionKey(older, CreateKeyXml(older, "sealed")));
        var kept = await App.Send<KeptDataProtectionKeys>(new ListDataProtectionKeys());

        await Assert
            .That(kept.Elements.Where(e => e.Contains(older) || e.Contains(newer)))
            .IsEquivalentTo(
                [CreateKeyXml(older, "sealed"), CreateKeyXml(newer, "sealed")],
                CollectionOrdering.Matching
            );
    }

    private static string CreateKeyName() => $"key-{Guid.NewGuid()}";

    private static string CreateKeyXml(string name, string sealedValue) =>
        $"<key id=\"{name}\"><sealed>{sealedValue}</sealed></key>";
}
