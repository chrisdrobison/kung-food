using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

/// <summary>Records past cooking for the recipes that have no cook log yet.</summary>
public static class CookLogFiller
{
    public static async Task FillCookLogAsync(Account account, DateOnly today, Tally tally)
    {
        var eaters = await EaterFiller.ReadEaterIdsAsync(account);
        foreach (var recipe in (account.Data.CookLog ?? []).GroupBy(e => e.Recipe))
        {
            var path = account.BuildPath($"recipes/{account.FindRecipeId(recipe.Key)}/cook-log");
            var item = $"Cook log of {recipe.Key}";
            var entries = await account.Api.GetAsync<List<CookLogEntryDetail>>(path, item);
            if (entries.Count > 0)
            {
                foreach (var _ in recipe)
                    tally.CountKept();
                continue;
            }

            foreach (var entry in recipe.OrderByDescending(e => e.DaysAgo))
            {
                await account.Api.PostAsync(
                    path,
                    new NewCookLogEntry(
                        today.AddDays(-entry.DaysAgo),
                        null,
                        entry.Note,
                        BuildVerdicts(entry.Verdicts, eaters, item)
                    ),
                    item
                );
                tally.CountAdded();
            }
        }
    }

    public static List<CookLogVerdictRequest> BuildVerdicts(
        Dictionary<string, CookLogVerdictKind>? verdicts,
        Dictionary<string, Guid> eaters,
        string item
    ) =>
        [
            .. (verdicts ?? []).Select(v =>
                eaters.TryGetValue(v.Key, out var eater)
                    ? new CookLogVerdictRequest(eater, v.Value)
                    : throw new SampleDataException($"{item}: there is no eater \"{v.Key}\".")
            ),
        ];
}
