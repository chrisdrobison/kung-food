using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ChoosingTheHouseholdSteps(SecondDevice second)
{
    [When("{string} opens their account on the second device")]
    public async Task WhenTheyOpenTheirAccount(string person) =>
        await second.Device.Page.GotoAsync("/account");

    [When("{string} switches to the household {string} on the second device")]
    public Task WhenTheySwitch(string person, string name) =>
        second.Screens.Household.ChooseHouseholdAsync(name);

    [Then("{string} on the second device is in the household {string}")]
    public Task ThenTheyAreIn(string person, string name) =>
        second.Screens.Household.ShouldShowHouseholdNameAsync(name);
}
