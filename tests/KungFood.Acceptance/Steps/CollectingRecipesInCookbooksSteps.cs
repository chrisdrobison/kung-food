using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class CollectingRecipesInCookbooksSteps(AppScreens screens)
{
    [When("I open my cookbooks")]
    public Task WhenIOpenMyCookbooks() => screens.Cookbooks.OpenListAsync();

    [When("I create a cookbook named {string}")]
    public Task WhenICreateACookbook(string name) => screens.Cookbooks.CreateAsync(name);

    [Then("the cookbook has no recipes yet")]
    public Task ThenTheCookbookIsEmpty() => screens.Cookbooks.ShouldBeEmptyAsync();

    [When("I put the recipe in the cookbook {string}")]
    public Task WhenIPutTheRecipeIn(string cookbook) =>
        screens.Cookbooks.PutTheOpenRecipeInAsync(cookbook);

    [When("I follow the cookbook {string} from the recipe")]
    public Task WhenIFollowTheCookbook(string cookbook) =>
        screens.Cookbooks.FollowFromTheRecipeAsync(cookbook);

    [When("I add the recipe {string} to this cookbook")]
    public Task WhenIAddTheRecipe(string title) => screens.Cookbooks.AddRecipeAsync(title);

    [When("I move {string} up one place")]
    public Task WhenIMoveUp(string title) => screens.Cookbooks.MoveUpAsync(title);

    [When("I reload the page")]
    public Task WhenIReload() => screens.Cookbooks.ReloadAsync();

    [When("I remove {string} from this cookbook")]
    public Task WhenIRemove(string title) => screens.Cookbooks.RemoveAsync(title);

    [When("I find duplicates in this cookbook")]
    public Task WhenIFindDuplicates() => screens.Cookbooks.FindDuplicatesAsync();

    [Then("the duplicates say {string}")]
    public Task ThenTheDuplicatesSay(string words) =>
        screens.Cookbooks.ShouldSayInDuplicatesAsync(words);

    [When("I remove the first duplicate")]
    public Task WhenIRemoveTheFirstDuplicate() => screens.Cookbooks.RemoveFirstDuplicateAsync();

    [When("I am done with the duplicates")]
    public Task WhenIAmDoneWithTheDuplicates() => screens.Cookbooks.FinishDuplicatesAsync();

    [When("I delete this cookbook")]
    public Task WhenIDelete() => screens.Cookbooks.DeleteAsync();

    [Then("the cookbook lists {string}")]
    public Task ThenTheCookbookListsOne(string a) => screens.Cookbooks.ShouldListInOrderAsync(a);

    [Then("the cookbook lists {string} then {string}")]
    public Task ThenTheCookbookListsTwo(string a, string b) =>
        screens.Cookbooks.ShouldListInOrderAsync(a, b);

    [When("I make a section named {string}")]
    public Task WhenIMakeASection(string name) => screens.Cookbooks.MakeSectionAsync(name);

    [When("I move {string} to the section {string}")]
    public Task WhenIMoveToTheSection(string title, string section) =>
        screens.Cookbooks.MoveToSectionAsync(title, section);

    [Then("the section {string} lists {string}")]
    public Task ThenTheSectionLists(string section, string title) =>
        screens.Cookbooks.ShouldListInSectionAsync(section, title);

    [Then("the recipe list still has {string} and {string}")]
    public async Task ThenTheRecipeListStillHas(string a, string b)
    {
        await screens.Recipes.ShouldListAsync(1, a);
        await screens.Recipes.ShouldListAsync(1, b);
    }

    [Then("I have no cookbooks")]
    public Task ThenIHaveNoCookbooks() => screens.Cookbooks.ShouldHaveNoCookbooksAsync();
}
