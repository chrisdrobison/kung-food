using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class PeopleWhoEatHereSteps(AppScreens screens)
{
    [When("I add the person {string} to my household")]
    public Task WhenIAddThePerson(string name) => screens.People.AddAsync(name);

    [Then("{string} is also listed under the foods someone does not eat")]
    public Task ThenIsListedUnderFoods(string name) =>
        screens.People.ShouldBeListedUnderFoodsAsync(name);

    [When("I remove the person {string} from my household")]
    public Task WhenIRemoveThePerson(string name) => screens.People.RemoveAsync(name);

    [Then("{string} is gone from my account")]
    public Task ThenIsGone(string name) => screens.People.ShouldBeGoneAsync(name);
}
