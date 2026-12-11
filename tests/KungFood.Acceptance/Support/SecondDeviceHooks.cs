using Reqnroll;

namespace KungFood.Acceptance.Support;

[Binding]
internal sealed class SecondDeviceHooks(SecondDevice second, ScenarioContext scenario)
{
    [AfterScenario]
    public Task CloseTheSecondDevice() =>
        second.FinishAsync(scenario.ScenarioInfo.Title, scenario.TestError is not null);
}
