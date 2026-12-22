using KungFood.Domain.Foods;

namespace KungFood.Specs.Rules.Foods;

public class SearchingFoods
{
    private static readonly FoodCatalogue Catalogue = FoodSeed.BuildCatalogue();

    private static IReadOnlyList<FoodMatch> SearchCatalogue(string text) => Catalogue.Search(text);

    [Test]
    public async Task A_food_is_found_by_any_of_its_names_with_the_name_it_goes_by_in_the_catalogue()
    {
        var found = SearchCatalogue("scallion");

        await Assert.That(found.Select(f => f.Food.Id)).Contains("green-onion");
        await Assert
            .That(found.First(f => f.Food.Id == "green-onion").Food.Name)
            .IsEqualTo("Green onion");
    }

    [Test]
    public async Task The_start_of_a_name_finds_it_and_case_and_accents_do_not_matter()
    {
        var byStart = SearchCatalogue("PEAN");
        var byAccent = SearchCatalogue("jalapeño");

        await Assert.That(byStart.Select(f => f.Food.Id)).Contains("peanut");
        await Assert.That(byStart.Select(f => f.Food.Id)).Contains("peanut-butter");
        await Assert.That(byAccent.Select(f => f.Food.Id)).Contains("jalapeno");
    }

    [Test]
    public async Task A_name_that_is_exact_comes_before_names_that_only_start_or_contain_the_words()
    {
        var found = SearchCatalogue("peanut");

        await Assert.That(found[0].Food.Id).IsEqualTo("peanut");
    }

    [Test]
    public async Task At_most_twenty_foods_come_back_and_nothing_found_is_empty()
    {
        var many = SearchCatalogue("a");
        var none = SearchCatalogue("zzzzqqqq");

        await Assert.That(many.Count).IsEqualTo(FoodCatalogue.SearchLimit);
        await Assert.That(none).IsEmpty();
    }

    [Test]
    public async Task A_blank_search_finds_nothing()
    {
        await Assert.That(SearchCatalogue("   ")).IsEmpty();
    }

    [Test]
    public async Task A_food_found_by_another_name_says_which()
    {
        var found = SearchCatalogue("rocket");

        await Assert.That(found[0].Food.Id).IsEqualTo("arugula");
        await Assert.That(found[0].MatchedName).IsEqualTo("rocket");
    }

    [Test]
    public async Task No_other_name_is_said_when_the_own_name_matches_as_well()
    {
        var found = SearchCatalogue("peanut");

        await Assert.That(found[0].MatchedName).IsNull();
    }

    [Test]
    public async Task Only_a_whole_name_is_exact()
    {
        var whole = SearchCatalogue("eggs");
        var part = SearchCatalogue("chees");

        await Assert.That(whole[0].Exact).IsTrue();
        await Assert.That(part.Any(f => f.Exact)).IsFalse();
    }

    [Test]
    public async Task A_food_matched_by_its_own_name_comes_before_one_matched_as_well_by_another()
    {
        var found = SearchCatalogue("cream").Select(f => f.Food.Id).ToList();

        await Assert.That(found.IndexOf("sour-cream")).IsGreaterThan(found.IndexOf("cream-cheese"));
        await Assert
            .That(found.IndexOf("almond-butter"))
            .IsGreaterThan(found.IndexOf("cream-of-tartar"));
    }

    [Test]
    public async Task Text_no_name_holds_finds_the_food_a_recipe_line_would_and_not_as_exact()
    {
        var found = SearchCatalogue("organic spinach");

        await Assert.That(found.Select(f => f.Food.Id)).IsEquivalentTo(["spinach"]);
        await Assert.That(found[0].Exact).IsFalse();
        await Assert.That(found[0].MatchedName).IsNull();
    }
}
