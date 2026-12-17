using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class CommentingOnARecipeSteps(AppScreens screens, SecondDevice second)
{
    [When("{string} comments {string} on the recipe on the second device")]
    public Task WhenTheyComment(string person, string text) =>
        second.Screens.RecipeComments.CommentAsync(text);

    [When("I comment {string} on the recipe")]
    public Task WhenIComment(string text) => screens.RecipeComments.CommentAsync(text);

    [When("{string} opens the recipe again to read the comments on the second device")]
    public Task WhenTheyReload(string person) => second.Screens.RecipeComments.ReloadAsync();

    [Then("I see the comment {string} from {string} of {string}")]
    public Task ThenISee(string text, string writer, string household) =>
        screens.RecipeComments.ShouldShowAsync(text, writer, household);

    [Then("{string} on the second device sees the comment {string} from {string} of {string}")]
    public Task ThenTheySee(string person, string text, string writer, string household) =>
        second.Screens.RecipeComments.ShouldShowAsync(text, writer, household);
}
