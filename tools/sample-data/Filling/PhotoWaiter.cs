using System.Diagnostics;
using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

/// <summary>Waits while the API processes the added photos, and gives up when none finishes for a minute.</summary>
public static class PhotoWaiter
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);
    private const int ReportEvery = 100;

    public static async Task WaitForPhotosAsync(Account account, IReadOnlyCollection<Guid> added)
    {
        var clock = Stopwatch.StartNew();
        var least = added.Count;
        var reported = added.Count;
        while (added.Count > 0)
        {
            var recipes = await account.Api.GetAsync<List<RecipeListItem>>(
                account.BuildPath("recipes"),
                "The recipes"
            );
            var ready = recipes
                .Where(r => r.Photo?.State == PhotoState.Ready)
                .Select(r => r.Id)
                .ToHashSet();
            var waiting = added.Count(id => !ready.Contains(id));
            if (waiting == 0)
                break;
            if (waiting < least)
            {
                least = waiting;
                clock.Restart();
            }
            if (clock.Elapsed > Limit)
            {
                Console.WriteLine(
                    $"{account.HouseholdName}: {waiting} photos are not processed yet"
                );
                break;
            }
            if (reported - waiting >= ReportEvery)
            {
                reported = waiting;
                Console.WriteLine($"{account.HouseholdName}: {waiting} photos left to process");
            }
            await Task.Delay(TimeSpan.FromSeconds(waiting > ReportEvery ? 5 : 1));
        }
    }
}
