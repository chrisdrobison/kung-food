namespace KungFood.Integration.Tests.UseCases;

/// <summary>Waits for work a message started elsewhere, such as a cascaded step, to show in what a query reads.</summary>
public static class Eventually
{
    public static async Task<bool> Is(Func<Task<bool>> condition, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                return false;
            await Task.Delay(20);
        }

        return true;
    }
}
