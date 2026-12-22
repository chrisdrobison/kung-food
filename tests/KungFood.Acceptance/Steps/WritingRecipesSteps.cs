using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WritingRecipesSteps(AppScreens screens, RecipeSeeder recipes)
{
    [When("I start a new recipe titled {string}")]
    public Task WhenIStartANewRecipe(string title) => screens.Editor.StartNewAsync(title);

    [When("I type the ingredient {string} into line {int} of ingredient group {int}")]
    public Task WhenITypeTheIngredient(string text, int line, int group) =>
        screens.Editor.TypeIngredientAsync(group, line, text);

    [Then(
        "the line shows the quantity {string}, the unit {string}, the food {string} and the note {string}"
    )]
    public Task ThenTheLineShowsTheParts(string quantity, string unit, string food, string note) =>
        screens.Editor.ShouldShowPartsAsync(quantity, unit, food, note);

    [When("I add an ingredient group named {string}")]
    public Task WhenIAddAnIngredientGroup(string name) =>
        screens.Editor.AddIngredientGroupAsync(name);

    [When("I type the step {string} into step {int}")]
    public Task WhenITypeTheStep(string text, int step) => screens.Editor.TypeStepAsync(step, text);

    [When("I save the recipe")]
    public Task WhenISaveTheRecipe() => screens.Editor.SaveAsync();

    [Then(
        "I see the recipe {string} with the ingredients {string} and {string} and the step {string}"
    )]
    public Task ThenISeeTheRecipe(string title, string first, string second, string step) =>
        screens.Editor.ShouldShowRecipeAsync(title, first, second, step);

    [When("I edit the recipe")]
    public Task WhenIEditTheRecipe() => screens.Editor.OpenEditorAsync();

    [Then("the editor shows an ingredient group named {string}")]
    public Task ThenTheEditorShowsAGroup(string name) =>
        screens.Editor.ShouldShowIngredientGroupNamedAsync(name);

    [When("I change the title to {string}")]
    public Task WhenIChangeTheTitle(string title) => screens.Editor.ChangeTitleAsync(title);

    [Then("the editor says the title is missing")]
    public Task ThenTheEditorSaysTheTitleIsMissing() =>
        screens.Editor.ShouldSayTheTitleIsMissingAsync();

    [Given("my household has a recipe {string} with the ingredients")]
    public Task GivenMyHouseholdHasARecipeWithIngredients(string title, DataTable table) =>
        recipes.AddAsync(title, table.Rows.Select(row => (row["group"], row["ingredient"])));

    [When("I focus the move handle of line {int} of ingredient group {int}")]
    public Task WhenIFocusTheMoveHandle(int line, int group) =>
        screens.Editor.FocusMoveHandleAsync(group, line);

    [When("I press Alt and the down arrow")]
    public Task WhenIPressAltAndTheDownArrow() => screens.Editor.PressAltDownAsync();

    [Then("line {int} of ingredient group {int} reads {string}")]
    public Task ThenTheLineReads(int line, int group, string text) =>
        screens.Editor.ShouldShowLineTextAsync(group, line, text);

    [Then("the move handle of line {int} of ingredient group {int} has focus")]
    public Task ThenTheMoveHandleHasFocus(int line, int group) =>
        screens.Editor.ShouldHaveFocusOnMoveHandleAsync(group, line);

    [Then("a screen reader is told {string}")]
    public Task ThenAScreenReaderIsTold(string announcement) =>
        screens.Editor.ShouldAnnounceAsync(announcement);

    [When("I drag line {int} of ingredient group {int} to the top of ingredient group {int}")]
    public Task WhenIDragTheLine(int line, int from, int to) =>
        screens.Editor.DragLineByTouchAsync(from, line, to);

    [When("I remove ingredient group {int}")]
    public Task WhenIRemoveTheGroup(int group) => screens.Editor.RemoveIngredientGroupAsync(group);

    [When("I paste the following into line {int} of ingredient group {int}")]
    public Task WhenIPaste(int line, int group, string text) =>
        screens.Editor.PasteIntoIngredientAsync(group, line, text);

    [Then("the editor says {string}")]
    public Task ThenTheEditorSays(string notice) => screens.Editor.ShouldSayAsync(notice);

    [When("I undo the paste")]
    public Task WhenIUndoThePaste() => screens.Editor.UndoPasteAsync();

    [Then("the editor has {int} ingredient group")]
    [Then("the editor has {int} ingredient groups")]
    public Task ThenTheEditorHasGroups(int count) =>
        screens.Editor.ShouldHaveIngredientGroupsAsync(count);

    [Then("ingredient group {int} is named {string}")]
    public Task ThenTheGroupIsNamed(int group, string name) =>
        screens.Editor.ShouldShowGroupNameAsync(group, name);

    [Then("I see the ingredient {string} in the group {string}")]
    public Task ThenISeeTheIngredientInTheGroup(string ingredient, string group) =>
        screens.Editor.ShouldShowIngredientInGroupAsync(ingredient, group);

    [When("I type {string} into step {int} key by key")]
    public Task WhenITypeKeyByKey(string text, int step) =>
        screens.Editor.TypeStepKeyByKeyAsync(step, text);

    [When("I pick the ingredient {string} from the list")]
    public Task WhenIPickTheIngredient(string name) =>
        screens.Editor.PickIngredientByClickAsync(name);

    [When("I choose the first ingredient in the list with the keyboard")]
    public Task WhenIChooseWithTheKeyboard() => screens.Editor.PickFirstIngredientByKeyboardAsync();

    [Then("step {int} reads {string} and shows the linked ingredient {string}")]
    public Task ThenStepReadsAndShowsTheLink(int step, string text, string linked) =>
        screens.Editor.ShouldReadStepWithLinkAsync(step, text, linked);

    [When("I remove line {int} of ingredient group {int}")]
    public Task WhenIRemoveTheLine(int line, int group) =>
        screens.Editor.RemoveIngredientLineAsync(group, line);

    [Then("I see the step {string} with {string} marked as the ingredient {string}")]
    public Task ThenISeeTheMarkedIngredient(string step, string marked, string line) =>
        screens.Editor.ShouldShowMarkedIngredientAsync(step, marked, line);

    [Then("I see the step {string} with no ingredient marked")]
    public Task ThenISeeTheStepWithNoMark(string step) =>
        screens.Editor.ShouldShowStepWithNoMarkedIngredientAsync(step);
}
