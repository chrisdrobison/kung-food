namespace KungFood.Integration.Tests.UseCases;

/// <summary>Waits for work a message started elsewhere, such as a cascaded step, to show in what a query reads.</summary>
public static class Eventually
{
    public static async Task<bool> Is(Func<Task<bool>> condition, int seconds = 120)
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

    /// <summary>As <see cref="Is"/>, and a timeout fails the test here, naming what was awaited.</summary>
    public static async Task MustHoldAsync(
        Func<Task<bool>> condition,
        string awaited,
        int seconds = 120
    )
    {
        if (!await Is(condition, seconds))
            throw new TimeoutException($"Gave up after {seconds} s waiting for {awaited}.");
    }
}
