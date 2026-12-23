using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

public static class EaterFiller
{
    public static async Task FillEatersAsync(Account account, Tally tally)
    {
        var eaters = await account.Api.GetAsync<List<EaterDetail>>(
            account.BuildPath("eaters"),
            "The eaters"
        );
        foreach (var wanted in account.Data.Eaters ?? [])
        {
            var eater = eaters.FirstOrDefault(e =>
                e.Name.Equals(wanted.Name, StringComparison.OrdinalIgnoreCase)
            );
            if (eater is null)
            {
                eater = await account.Api.PostAsync<EaterDetail>(
                    account.BuildPath("eaters"),
                    new NewEater(wanted.Name, wanted.DietaryFlags ?? []),
                    $"Eater {wanted.Name}"
                );
                tally.CountAdded();
            }
            else
                tally.CountKept();

            if (wanted.Foods is { Count: > 0 } foods && eater.Foods.Count == 0)
                await account.Api.PutAsync(
                    account.BuildPath($"eaters/{eater.Id}/foods"),
                    new EaterFoodsChanges([
                        .. foods.Select(f => new EaterFoodRequest(f.Food, f.Kind)),
                    ]),
                    $"The foods {wanted.Name} does not eat"
                );
        }
    }

    public static async Task<Dictionary<string, Guid>> ReadEaterIdsAsync(Account account)
    {
        var eaters = await account.Api.GetAsync<List<EaterDetail>>(
            account.BuildPath("eaters"),
            "The eaters"
        );
        return eaters.ToDictionary(e => e.Name, e => e.Id, StringComparer.OrdinalIgnoreCase);
    }
}
