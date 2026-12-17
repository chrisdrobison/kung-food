using Reqnroll;

namespace KungFood.Acceptance.Support;

[Binding]
internal sealed class SignedOutReaderHooks(SignedOutReader reader, ScenarioContext scenario)
{
    [AfterScenario]
    public Task CloseTheReader() =>
        reader.FinishAsync(scenario.ScenarioInfo.Title, scenario.TestError is not null);
}
