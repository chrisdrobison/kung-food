using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Shares a cookbook with another household, then adds what it receives as new.</summary>
public static class ShareFiller
{
    public static async Task FillShareAsync(Account from, Account to, ShareData share, Tally tally)
    {
        var item = $"Sharing {share.Cookbook}";
        var cookbook = (await CookbookFiller.ListCookbooksAsync(from)).FirstOrDefault(c =>
            c.Name.Equals(share.Cookbook, StringComparison.OrdinalIgnoreCase)
        ) ?? throw new SampleDataException($"{item}: there is no such cookbook.");
        var path = from.BuildPath($"cookbooks/{cookbook.Id}/shares");
        var shares = await from.Api.GetAsync<List<CookbookShareItem>>(path, item);

        if (shares.Any(s => s.HouseholdName == to.HouseholdName))
            tally.CountKept();
        else
        {
            var link = await from.Api.PostAsync<CreatedCookbookShare>(
                path,
                new NewCookbookShare(share.Role),
                item
            );
            await to.Api.PostAsync(
                to.BuildPath("shared-cookbooks/accept"),
                new CookbookShareToken(link.Token),
                item
            );
            tally.CountAdded();
        }

        foreach (var key in share.AddedLater ?? [])
            await CookbookFiller.AddRecipeAsync(from, cookbook.Id, from.FindRecipeId(key));
    }
}
