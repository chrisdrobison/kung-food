using Reqnroll;

namespace KungFood.Acceptance.Support;

[Binding]
internal sealed class DeviceHooks(Device device, ScenarioContext scenario)
{
    [BeforeScenario]
    public Task GiveThePersonADevice() => device.StartAsync();

    [AfterScenario]
    public Task KeepEvidenceOfAFailure() =>
        device.FinishAsync(scenario.ScenarioInfo.Title, scenario.TestError is not null);
}
