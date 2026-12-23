using System.Diagnostics;
using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

/// <summary>Waits for the API to process the added photos, and says so when it has not.</summary>
public static class PhotoWaiter
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    public static async Task WaitForPhotosAsync(Account account, IReadOnlyCollection<Guid> added)
    {
        var clock = Stopwatch.StartNew();
        while (added.Count > 0)
        {
            var recipes = await account.Api.GetAsync<List<RecipeListItem>>(
                account.BuildPath("recipes"),
                "The recipes"
            );
            var waiting = recipes.Count(r =>
                added.Contains(r.Id) && r.Photo?.State != PhotoState.Ready
            );
            if (waiting == 0)
                break;
            if (clock.Elapsed > Limit)
            {
                Console.WriteLine(
                    $"{account.HouseholdName}: {waiting} photos are not processed yet"
                );
                break;
            }
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }
}
