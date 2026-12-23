using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Fills what the sample households lack, one section at a time.</summary>
public static class SampleFiller
{
    public static async Task FillAsync(Uri address, SampleSet sample, DateOnly today)
    {
        var accounts = new Dictionary<string, Account>();
        var tally = new Tally("Accounts");
        foreach (var household in sample.Households.Households)
            accounts[household.Key] = await AccountOpener.OpenAccountAsync(
                address,
                household,
                tally
            );
        tally.Print();

        await FillSectionAsync("Eaters", accounts, EaterFiller.FillEatersAsync);

        var photographed = new Dictionary<Account, List<Guid>>();
        await FillSectionAsync("Recipes", accounts, async (account, recipes) =>
            photographed[account] = await RecipeFiller.FillRecipesAsync(account, sample, recipes)
        );

        await FillSectionAsync("Cookbooks", accounts, CookbookFiller.FillCookbooksAsync);

        var shares = new Tally("Shared cookbooks");
        foreach (var share in sample.Households.Shares ?? [])
            await ShareFiller.FillShareAsync(
                FindAccount(accounts, share.From),
                FindAccount(accounts, share.To),
                share,
                shares
            );
        shares.Print();

        await FillSectionAsync("Cook log entries", accounts, (account, entries) =>
            CookLogFiller.FillCookLogAsync(account, today, entries)
        );
        await FillSectionAsync("Planned meals", accounts, (account, meals) =>
            WeekFiller.FillWeeksAsync(account, today, meals)
        );
        await FillSectionAsync("Pantry stock", accounts, PantryFiller.FillPantryAsync);
        await FillSectionAsync("Shopping items", accounts, ShoppingFiller.FillShoppingAsync);
        await FillSectionAsync("Menus", accounts, (account, menus) =>
            MenuFiller.FillMenusAsync(account, today, menus)
        );

        foreach (var (account, added) in photographed)
            await PhotoWaiter.WaitForPhotosAsync(account, added);
    }

    private static async Task FillSectionAsync(
        string section,
        Dictionary<string, Account> accounts,
        Func<Account, Tally, Task> fill
    )
    {
        var tally = new Tally(section);
        foreach (var account in accounts.Values)
            await fill(account, tally);
        tally.Print();
    }

    private static Account FindAccount(Dictionary<string, Account> accounts, string key) =>
        accounts.TryGetValue(key, out var account)
            ? account
            : throw new SampleDataException($"There is no household with the key \"{key}\".");
}
