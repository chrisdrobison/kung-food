using KungFood.Acceptance.Screens;

namespace KungFood.Acceptance.Support;

// The same person's other phone or laptop, started only in a scenario that asks for it.
public sealed class SecondDevice
{
    public Device Device { get; } = new();

    public AppScreens Screens { get; }

    public bool Started { get; private set; }

    public SecondDevice() => Screens = new AppScreens(Device);

    public async Task StartAsync()
    {
        await Device.StartAsync();
        Started = true;
    }

    public Task FinishAsync(string scenario, bool failed) =>
        Started ? Device.FinishAsync($"{scenario} (second device)", failed) : Task.CompletedTask;
}
