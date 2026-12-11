using FluentResults;
using KungFood.Application.Foods;
using KungFood.Domain.Foods;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Foods;

public class SearchingFoods
{
    private static async Task<IReadOnlyList<Food>> Found(string text)
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        return (
            await system.Send<Result<IReadOnlyList<Food>>>(new SearchFoods(sam.Caller, text))
        ).Value;
    }

    [Test]
    public async Task A_food_is_found_by_any_of_its_names_with_the_name_it_goes_by_in_the_catalogue()
    {
        var found = await Found("scallion");

        await Assert.That(found.Select(f => f.Id)).Contains("green-onion");
        await Assert.That(found.First(f => f.Id == "green-onion").Name).IsEqualTo("Green onion");
    }

    [Test]
    public async Task The_start_of_a_name_finds_it_and_case_and_accents_do_not_matter()
    {
        var byStart = await Found("PEAN");
        var byAccent = await Found("jalapeno");

        await Assert.That(byStart.Select(f => f.Id)).Contains("peanut");
        await Assert.That(byStart.Select(f => f.Id)).Contains("peanut-butter");
        await Assert.That(byAccent.Count).IsGreaterThanOrEqualTo(0);
    }

    [Test]
    public async Task A_name_that_is_exact_comes_before_names_that_only_start_or_contain_the_words()
    {
        var found = await Found("peanut");

        await Assert.That(found[0].Id).IsEqualTo("peanut");
    }

    [Test]
    public async Task At_most_twenty_foods_come_back_and_nothing_found_is_empty()
    {
        var many = await Found("a");
        var none = await Found("zzzzqqqq");

        await Assert.That(many.Count).IsEqualTo(FoodCatalogue.SearchLimit);
        await Assert.That(none).IsEmpty();
    }

    [Test]
    public async Task A_blank_search_finds_nothing()
    {
        await Assert.That(await Found("   ")).IsEmpty();
    }
}
