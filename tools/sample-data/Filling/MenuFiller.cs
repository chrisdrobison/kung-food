using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

/// <summary>Creates the missing menus and their dishes.</summary>
public static class MenuFiller
{
    public static async Task FillMenusAsync(Account account, DateOnly today, Tally tally)
    {
        var path = account.BuildPath("menus");
        var existing = await account.Api.GetAsync<List<MenuListItem>>(path, "The menus");
        foreach (var wanted in account.Data.Menus ?? [])
        {
            var item = $"Menu {wanted.Name}";
            var found = existing.FirstOrDefault(m =>
                m.Name.Equals(wanted.Name, StringComparison.OrdinalIgnoreCase)
            );
            MenuDetail menu;
            if (found is null)
            {
                menu = await account.Api.PostAsync<MenuDetail>(
                    path,
                    new NewMenu(
                        wanted.Name,
                        today.AddDays(wanted.DaysAhead),
                        wanted.ServeTime,
                        wanted.People
                    ),
                    item
                );
                tally.CountAdded();
            }
            else
            {
                menu = await account.Api.GetAsync<MenuDetail>($"{path}/{found.Id}", item);
                tally.CountKept();
            }

            foreach (var recipe in wanted.Dishes.Select(account.FindRecipeId))
                if (menu.Dishes.All(d => d.RecipeId != recipe))
                    await account.Api.PostAsync(
                        $"{path}/{menu.Id}/dishes",
                        new NewMenuDish(recipe),
                        item
                    );
        }
    }
}
