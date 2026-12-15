using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class ReadingPantryPhotos
{
    private static readonly Guid Freezer = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Cupboard = Guid.Parse("00000000-0000-4000-8000-00000000000b");

    private static readonly FoodCatalogue Catalogue = new([
        new Food("green-pea", "Green pea", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("flour", "Flour", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
    ]);

    private static HouseholdPantry Pantry =>
        new([
            new(Freezer, "Freezer", [new(Guid.NewGuid(), "green-pea", StockState.Out, null)]),
            new(
                Cupboard,
                "Cupboard",
                [
                    new(Guid.NewGuid(), "green-pea", StockState.Have, null),
                    new(Guid.NewGuid(), "flour", StockState.Have, null),
                ]
            ),
        ]);

    private static PantryPhotoProposal Read(params string[] names) =>
        PantryPhotoReading.Read(
            new PantryPhotoAnswer([.. names.Select(n => new PantryPhotoItem(n))]),
            Catalogue,
            Pantry
        );

    [Test]
    public async Task A_name_is_matched_to_one_catalogue_food_and_one_that_matches_nothing_is_given_back()
    {
        var read = Read("green peas", "mystery jar");

        await Assert.That(read.Foods.Select(f => f.FoodId)).IsEquivalentTo(["green-pea"]);
        await Assert.That(read.Foods.Single().Name).IsEqualTo("Green pea");
        await Assert.That(read.NotMatched).IsEquivalentTo(["mystery jar"]);
    }

    [Test]
    public async Task A_food_named_twice_is_proposed_once_and_a_name_not_matched_twice_is_given_once()
    {
        var read = Read("rice", "Rices", "Mystery Jar", "mystery jar");

        await Assert.That(read.Foods.Select(f => f.FoodId)).IsEquivalentTo(["rice"]);
        await Assert.That(read.NotMatched).IsEquivalentTo(["Mystery Jar"]);
    }

    [Test]
    public async Task A_food_says_the_first_location_in_the_households_order_that_stocks_it()
    {
        var read = Read("green pea", "flour", "rice");

        await Assert
            .That(read.Foods.Single(f => f.FoodId == "green-pea").StockedIn)
            .IsEqualTo(Freezer);
        await Assert
            .That(read.Foods.Single(f => f.FoodId == "flour").StockedIn)
            .IsEqualTo(Cupboard);
        await Assert.That(read.Foods.Single(f => f.FoodId == "rice").StockedIn).IsNull();
    }

    [Test]
    public async Task A_name_not_matched_keeps_only_letters_digits_spaces_and_hyphens()
    {
        var read = Read("  jar <b>of</b>\n\"jam\"  no. 5-a  ", "!!!", "   ");

        await Assert.That(read.NotMatched).IsEquivalentTo(["jar bofb jam no 5-a"]);
    }

    [Test]
    public async Task A_name_longer_than_60_characters_is_left_out()
    {
        var read = Read(new string('a', 61), new string('b', 60));

        await Assert.That(read.NotMatched).IsEquivalentTo([new string('b', 60)]);
    }

    [Test]
    public async Task At_most_60_items_are_taken_and_at_most_20_names_not_matched_given()
    {
        var names = Enumerable.Range(1, 80).Select(i => $"thing {i}").ToArray();

        var read = PantryPhotoReading.Read(
            new PantryPhotoAnswer([.. names.Select(n => new PantryPhotoItem(n))]),
            Catalogue,
            Pantry
        );
        var beyond = Read([.. Enumerable.Repeat("x", 60), "rice"]);

        await Assert.That(read.NotMatched.Count).IsEqualTo(20);
        await Assert.That(read.NotMatched[0]).IsEqualTo("thing 1");
        await Assert.That(beyond.Foods).IsEmpty();
    }
}
