using Reqnroll;

namespace KungFood.Acceptance.Support;

[Binding]
internal sealed class RecipeSiteHooks(ScenarioRecipeSite site)
{
    [AfterScenario]
    public Task StopTheRecipeSite() => site.StopAsync();
}
