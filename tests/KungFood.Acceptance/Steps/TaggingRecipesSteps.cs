using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class TaggingRecipesSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given("my household has a recipe {string} tagged {string}")]
    public Task GivenARecipeTagged(string title, string tag) =>
        recipes.AddAsync(title, "lentils", "Simmer.", [tag]);

    [Given("my household has a recipe {string} tagged {string} and {string}")]
    public Task GivenARecipeTaggedTwice(string title, string first, string second) =>
        recipes.AddAsync(title, "chickpeas", "Simmer.", [first, second]);

    [When("I add the tag {string}")]
    public Task WhenIAddTheTag(string tag) => screens.Tags.AddAsync(tag);

    [When("I add the tag {string} by typing {string} and choosing it from the suggestions")]
    public Task WhenIAddTheTagFromSuggestions(string tag, string typed) =>
        screens.Tags.AddFromSuggestionsAsync(typed, tag);

    [Then("the recipe shows the tags {string} and {string}")]
    public Task ThenTheRecipeShowsTheTags(string first, string second) =>
        screens.Tags.ShouldShowOnTheRecipeAsync(first, second);

    [When("I follow the tag {string}")]
    public Task WhenIFollowTheTag(string tag) => screens.Tags.FollowAsync(tag);

    [When("I filter the list by the tag {string}")]
    public Task WhenIFilterByTheTag(string tag) => screens.Tags.ToggleAsync(tag, pressed: true);

    [When("I remove the filter {string}")]
    public Task WhenIRemoveTheFilter(string tag) => screens.Tags.ToggleAsync(tag, pressed: false);

    [Then("the list shows the recipes {string}, {string} and {string} and says {string}")]
    public Task ThenTheListShowsThreeAndSays(string a, string b, string c, string status) =>
        screens.Tags.ShouldListAsync([a, b, c], status);

    [Then("the list shows the recipes {string} and says {string}")]
    public Task ThenTheListShowsOneAndSays(string a, string status) =>
        screens.Tags.ShouldListAsync([a], status);

    [Then("the list shows the recipes {string}, {string} and {string}")]
    public Task ThenTheListShowsThree(string a, string b, string c) =>
        screens.Tags.ShouldListAsync([a, b, c], null);

    [When("I rename the tag {string} to {string}")]
    public Task WhenIRenameTheTag(string from, string to) => screens.Tags.RenameAsync(from, to);

    [Then("the tag filter offers {string} and {string}")]
    public Task ThenTheFilterOffersTwo(string a, string b) => screens.Tags.ShouldOfferAsync([a, b]);

    [Then("the tag filter offers only {string}")]
    public Task ThenTheFilterOffersOne(string a) => screens.Tags.ShouldOfferAsync([a]);

    [Then("the list shows the recipes {string} and {string} and says {string}")]
    public Task ThenTheListShowsTwoAndSays(string a, string b, string status) =>
        screens.Tags.ShouldListAsync([a, b], status);
}
