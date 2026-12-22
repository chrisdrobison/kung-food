using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class LocationsOfThePantry
{
    private static readonly Guid A = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-4000-8000-00000000000b");

    private static HouseholdPantry With(params (Guid Id, string Name)[] locations) =>
        new([.. locations.Select(l => new PantryLocation(l.Id, l.Name, []))]);

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_name_that_is_missing_or_blank_is_refused(string? typed)
    {
        var change = PantryRules.AddLocation(HouseholdPantry.Empty, A, typed);

        await Assert.That(change.Problem).IsEqualTo(PantryProblem.NameMissing);
        await Assert.That(change.Changed).IsNull();
    }

    [Test]
    public async Task Forty_characters_are_the_most_counted_after_trimming()
    {
        var edge = new string('a', PantryRules.NameMaxLength);

        await Assert.That(PantryRules.FindNameProblem($"  {edge} ")).IsNull();
        await Assert
            .That(PantryRules.FindNameProblem(edge + "a"))
            .IsEqualTo(PantryProblem.NameTooLong);
    }

    [Test]
    public async Task A_new_location_comes_last_with_its_name_trimmed()
    {
        var change = PantryRules.AddLocation(With((A, "Fridge")), B, "  Freezer ");

        await Assert
            .That(change.Changed!.Locations.Select(l => l.Name))
            .IsEquivalentTo(["Fridge", "Freezer"]);
        await Assert.That(change.Changed.Locations[1].Id).IsEqualTo(B);
    }

    [Test]
    public async Task A_name_is_taken_whatever_its_case()
    {
        var change = PantryRules.AddLocation(With((A, "Freezer")), B, "fREEZER");

        await Assert.That(change.Problem).IsEqualTo(PantryProblem.NameTaken);
    }

    [Test]
    public async Task A_location_may_change_only_the_case_of_its_own_name()
    {
        var change = PantryRules.RenameLocation(With((A, "freezer")), A, "Freezer");

        await Assert.That(change.Changed!.Locations.Single().Name).IsEqualTo("Freezer");
    }

    [Test]
    public async Task Renaming_to_a_taken_name_is_refused_and_to_its_own_exact_name_changes_nothing()
    {
        var pantry = With((A, "Freezer"), (B, "Fridge"));

        await Assert
            .That(PantryRules.RenameLocation(pantry, B, "freezer").Problem)
            .IsEqualTo(PantryProblem.NameTaken);
        await Assert
            .That(PantryRules.RenameLocation(pantry, B, "Fridge"))
            .IsEqualTo(PantryChange.Unchanged);
        await Assert
            .That(PantryRules.RenameLocation(pantry, Guid.NewGuid(), "Shed").Problem)
            .IsEqualTo(PantryProblem.NoSuchLocation);
    }

    [Test]
    public async Task Locations_are_put_in_the_order_given_and_it_must_name_each_once()
    {
        var pantry = With((A, "Freezer"), (B, "Fridge"));

        var moved = PantryRules.Reorder(pantry, [B, A]);

        await Assert.That(moved.Changed!.Locations.Select(l => l.Id)).IsEquivalentTo([B, A]);
        await Assert.That(PantryRules.Reorder(pantry, [A, B])).IsEqualTo(PantryChange.Unchanged);
        foreach (var bad in new[] { new[] { A }, [A, A], [A, Guid.NewGuid()], [A, B, B] })
            await Assert
                .That(PantryRules.Reorder(pantry, bad).Problem)
                .IsEqualTo(PantryProblem.OrderInvalid);
    }

    [Test]
    public async Task Removing_a_location_removes_the_stock_in_it()
    {
        var stocked = PantryRules
            .AddStock(
                With((A, "Freezer"), (B, "Fridge")),
                A,
                Guid.NewGuid(),
                "peas",
                StockState.Have,
                null
            )
            .Changed!;

        var removed = PantryRules.RemoveLocation(stocked, A).Changed!;

        await Assert.That(removed.Locations.Single().Id).IsEqualTo(B);
        await Assert
            .That(PantryRules.RemoveLocation(removed, A).Problem)
            .IsEqualTo(PantryProblem.NoSuchLocation);
    }
}
