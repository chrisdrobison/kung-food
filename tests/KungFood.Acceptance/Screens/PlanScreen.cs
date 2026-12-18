using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PlanScreen(Device device)
{
    private ILocator Page => device.Page.Locator("[data-plan-page]");

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Plan", Exact = true })
            .Locator("visible=true")
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/plan"));
        await Expect(Page.Locator("[data-plan-day]")).ToHaveCountAsync(7);
    }

    public async Task GoToNextWeekAsync(bool expectEmpty = true)
    {
        var week = Page.Locator("[data-plan-week]");
        var current = await week.GetAttributeAsync("data-week");
        await device.Page.RunAndWaitForResponseAsync(
            () => Page.Locator("[data-plan-next]").ClickAsync(),
            response =>
                response.Url.Contains("/week-plans/", StringComparison.Ordinal)
                && response.Request.Method == "GET"
        );
        await Expect(week).Not.ToHaveAttributeAsync("data-week", current!);
        if (expectEmpty)
            await Expect(Page.Locator("[data-planned-meal]")).ToHaveCountAsync(0);
    }

    public async Task AddTheWeekToTheShoppingListAsync()
    {
        await Page.Locator("[data-plan-shop]").ClickAsync();
        var confirm = Dialog.Locator("[data-plan-shop-confirm]");
        await Expect(confirm).ToBeEnabledAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.EndsWith("/shopping-list", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-shop-done]")).ToBeVisibleAsync();
    }

    public Task ShouldSayAfterAddingTheWeekAsync(string words) =>
        Expect(Dialog.Locator("[data-plan-shop-left-out]")).ToHaveTextAsync(words);

    public async Task FollowTheShoppingListLinkAsync()
    {
        await Dialog.Locator("[data-plan-shop-link]").ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/shopping$"));
        await Expect(device.Page.Locator("[data-shopping-page]")).ToBeVisibleAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public Task AddRecipeAsync(string title, string day) => AddRecipeOnAsync(title, DayOf(day));

    // Today is found on the page, so the journey works whatever weekday it runs on.
    public Task AddRecipeTodayAsync(string title) => AddRecipeOnAsync(title, Today);

    public async Task ReloadAsync()
    {
        await device.Page.RunAndWaitForResponseAsync(
            () => device.Page.ReloadAsync(),
            response =>
                response.Url.Contains("/week-plans/", StringComparison.Ordinal)
                && response.Request.Method == "GET"
        );
        await Expect(Page.Locator("[data-plan-day]")).ToHaveCountAsync(7);
    }

    public async Task ShouldAskHowItWentAsync(string title) =>
        await Expect(MealOf(title).Locator("[data-planned-ask]")).ToBeVisibleAsync();

    public async Task ShouldNotAskHowItWentAsync(string title) =>
        await Expect(MealOf(title).Locator("[data-planned-ask]")).ToHaveCountAsync(0);

    public async Task ChooseToRecordAsync(string title)
    {
        await MealOf(title).Locator("[data-planned-record]").ClickAsync();
        await Expect(device.Page.Locator("[data-cook-log-form] [data-verdict-eater]"))
            .ToHaveCountAsync(2);
    }

    public async Task ShouldShowCookedAsync(string title) =>
        await Expect(MealOf(title).Locator("[data-planned-cooked]")).ToBeVisibleAsync();

    public async Task ShouldShowVerdictAsync(string title, string verdict, string eater) =>
        await Expect(
                MealOf(title)
                    .Locator($"[data-planned-verdict][data-verdict='{verdict}']")
                    .Filter(new() { HasText = eater })
            )
            .ToHaveCountAsync(1);

    public async Task SuggestMealsAsync()
    {
        await Page.Locator("[data-plan-suggest]").ClickAsync();
        var go = Dialog.Locator("[data-plan-suggest-go]");
        await Expect(go).ToBeEnabledAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => go.ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-proposed-day]").First).ToBeVisibleAsync();
    }

    private string? _kept;
    private List<string> _shown = [];

    public async Task SuggestMealsForTheFirstDaysAsync(int days, int leftoversNights)
    {
        await Page.Locator("[data-plan-suggest]").ClickAsync();
        var rows = Dialog.Locator("[data-plan-suggest-day]");
        for (var index = await rows.CountAsync() - 1; index >= days; index--)
            await rows.Nth(index).GetByRole(AriaRole.Checkbox).ClickAsync();
        await Dialog
            .Locator("[data-plan-suggest-leftovers] select")
            .SelectOptionAsync(leftoversNights.ToString());
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-suggest-go]").ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-proposed-day]").First).ToBeVisibleAsync();
    }

    public async Task ShouldSuggestMealsAndLeftoversAsync(int meals, int leftovers)
    {
        await Expect(Dialog.Locator("[data-plan-proposed-pick]")).ToHaveCountAsync(meals);
        await Expect(Dialog.Locator("[data-plan-proposed-leftovers]")).ToHaveCountAsync(leftovers);
    }

    public async Task KeepTheFirstSuggestionAsync()
    {
        _shown = [.. await Dialog.Locator("[data-plan-proposed-pick] a").AllInnerTextsAsync()];
        _kept = _shown[0];
        var keep = Dialog.Locator("[data-plan-proposed-keep]").First;
        await keep.ClickAsync();
        await Expect(keep).ToHaveAttributeAsync("aria-pressed", "true");
    }

    public async Task AskForOtherSuggestionsAsync()
    {
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-suggest-others]").ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-suggest-loading]")).ToHaveCountAsync(0);
    }

    public async Task ShouldStillSuggestTheKeptMealAsync() =>
        await Expect(Dialog.Locator("[data-plan-proposed-pick] a").First).ToHaveTextAsync(_kept!);

    public async Task ShouldSuggestADifferentOtherMealAsync()
    {
        var now = await Dialog.Locator("[data-plan-proposed-pick] a").AllInnerTextsAsync();
        await Assert.That(now.Where(title => title != _kept).Intersect(_shown)).IsEmpty();
        await Assert.That(now.Count(title => title != _kept)).IsEqualTo(now.Count - 1);
    }

    public async Task ShouldListTheKeptMealAsync() =>
        await Expect(Page.Locator("[data-planned-meal]").Filter(new() { HasText = _kept! }).First)
            .ToBeVisibleAsync();

    public async Task ShouldListLeftoversMealsAsync(int count) =>
        await Expect(Page.Locator("[data-planned-leftovers-of]")).ToHaveCountAsync(count);

    public async Task SuggestMealsForTodayWithoutAsync(string eater, int minutes)
    {
        await Page.Locator("[data-plan-suggest]").ClickAsync();
        var night = Dialog.Locator($"[data-plan-suggest-day][data-day='{await TodayAsync()}']");
        await night
            .Locator("[data-plan-suggest-eater]")
            .Filter(new() { HasText = eater })
            .ClickAsync();
        await night
            .Locator("[data-plan-suggest-limit] select")
            .SelectOptionAsync(minutes.ToString());
        var go = Dialog.Locator("[data-plan-suggest-go]");
        await device.Page.RunAndWaitForResponseAsync(
            () => go.ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-proposed-day]").First).ToBeVisibleAsync();
    }

    public async Task ShouldListTodayForOnlyAsync(string title, string eater)
    {
        var meal = Today.Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal.Locator("[data-planned-eaters]")).ToHaveTextAsync($"Eating: {eater}");
    }

    public async Task ShouldSuggestForTodayAsync(string title, string reason)
    {
        var pick = ProposedToday(await TodayAsync()).Locator("[data-plan-proposed-pick]");
        await Expect(pick).ToContainTextAsync(title);
        await Expect(pick.Locator("[data-plan-proposed-reason]").Filter(new() { HasText = reason }))
            .ToHaveCountAsync(1);
    }

    public async Task ShouldSuggestAsync(string title, string reason)
    {
        var pick = Dialog.Locator("[data-plan-proposed-pick]").Filter(new() { HasText = title });
        await Expect(pick.Locator("[data-plan-proposed-reason]").Filter(new() { HasText = reason }))
            .ToHaveCountAsync(1);
    }

    public async Task ShouldListMealAsync(string title) =>
        await Expect(Page.Locator("[data-planned-meal]").Filter(new() { HasText = title }))
            .ToHaveCountAsync(1);

    public async Task ShouldNotSuggestForTodayAsync(string title)
    {
        var day = ProposedToday(await TodayAsync());
        await Expect(day).ToBeVisibleAsync();
        await Expect(day.Filter(new() { HasText = title })).ToHaveCountAsync(0);
    }

    public async Task ShouldSayLeftOutAsync(int count) =>
        await Expect(Dialog.Locator("[data-plan-suggest-left-out]"))
            .ToHaveAttributeAsync("data-count", count.ToString());

    public async Task AddTheSuggestedMealsAsync()
    {
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-suggest-accept]").ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal/accepted", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task ShouldListTodayForEveryoneAsync(string title)
    {
        var meal = Today.Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-eaters]")).ToHaveCountAsync(0);
    }

    public async Task ShouldShowAllSevenDaysWithoutScrollingSidewaysAsync()
    {
        var viewport = device.Page.ViewportSize!.Width;
        var days = Page.Locator("[data-plan-day]");
        for (var at = 0; at < 7; at++)
        {
            var box = (await days.Nth(at).BoundingBoxAsync())!;
            if (box.X < 0 || box.X + box.Width > viewport)
                throw new Exception($"Day {at + 1} is not within the {viewport} px viewport.");
        }
        await ShouldNotScrollSidewaysAsync();
    }

    public async Task ShouldShowTheDaysUnderEachOtherAsync()
    {
        var days = Page.Locator("[data-plan-day]");
        var first = (await days.Nth(0).BoundingBoxAsync())!;
        var second = (await days.Nth(1).BoundingBoxAsync())!;
        if (second.Y < first.Y + first.Height - 1 || second.X != first.X)
            throw new Exception("The second day is not under the first.");
        await ShouldNotScrollSidewaysAsync();
    }

    private async Task ShouldNotScrollSidewaysAsync()
    {
        var wider = await device.Page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > document.documentElement.clientWidth"
        );
        if (wider)
            throw new Exception("The page scrolls sideways.");
        var days = (await Page.Locator("[data-plan-days]").BoundingBoxAsync())!;
        if (days.X < 0 || days.X + days.Width > device.Page.ViewportSize!.Width)
            throw new Exception("The plan is wider than the window.");
    }

    public async Task<string> TodayAsync() => (await Today.GetAttributeAsync("data-date"))!;

    private async Task AddRecipeOnAsync(string title, ILocator day)
    {
        await day.Locator("[data-plan-add]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () =>
                Dialog
                    .Locator("[data-plan-add-result]")
                    .Filter(new() { HasText = title })
                    .ClickAsync(),
            response =>
                response.Url.EndsWith("/meals", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task MoveWithTheKeyboardAsync(string title, string day)
    {
        await MealOf(title).GetByRole(AriaRole.Button, new() { Name = "More for" }).FocusAsync();
        await device.Page.Keyboard.PressAsync("Enter");
        var move = device.Page.Locator("[role='menuitem'][data-planned-move]");
        await Expect(move).ToBeVisibleAsync();
        for (var presses = 0; presses < 10 && !await IsFocusedAsync(move); presses++)
            await device.Page.Keyboard.PressAsync("ArrowDown");
        await device.Page.Keyboard.PressAsync("Enter");
        await Expect(Dialog).ToBeVisibleAsync();
        var choice = Dialog.GetByLabel("Day", new() { Exact = true });
        await choice.FocusAsync();
        await device.Page.Keyboard.TypeAsync(day);
        await device.Page.RunAndWaitForResponseAsync(
            async () =>
            {
                await Dialog.Locator("[data-plan-move-confirm]").FocusAsync();
                await device.Page.Keyboard.PressAsync("Enter");
            },
            response =>
                response.Url.EndsWith("/place", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task PlanTheOpenRecipeAsync(string day)
    {
        await device.Page.Locator("[data-plan-this]").ClickAsync();
        var choice = Dialog.GetByLabel("Day", new() { Exact = true });
        var value = await choice
            .Locator("option")
            .Filter(new() { HasText = day })
            .First.GetAttributeAsync("value");
        await choice.SelectOptionAsync(value!);
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-this-confirm]").ClickAsync(),
            response =>
                response.Url.EndsWith("/meals", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog.Locator("[data-plan-this-done]")).ToBeVisibleAsync();
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task PlanLeftoversAsync(string title, string day, bool keepScale)
    {
        await ChooseFromMenuAsync(RecipeMealOf(title), "planned-leftovers");
        await Expect(Dialog.Locator("[data-plan-leftovers-form]")).ToBeVisibleAsync();
        var choice = Dialog.Locator("[data-plan-leftovers-day] select");
        var value = await choice
            .Locator("option")
            .Filter(new() { HasText = day })
            .First.GetAttributeAsync("value");
        await choice.SelectOptionAsync(value!);
        if (keepScale)
            await Dialog
                .Locator("[data-plan-leftovers-keep-scale]")
                .GetByRole(AriaRole.Checkbox)
                .ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-leftovers-confirm]").ClickAsync(),
            response =>
                response.Url.EndsWith("/meals", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task MoveLeftoversAsync(string title, string day)
    {
        await ChooseFromMenuAsync(LeftoversOf(title), "planned-move");
        var choice = Dialog.GetByLabel("Day", new() { Exact = true });
        var value = await choice
            .Locator("option")
            .Filter(new() { HasText = day })
            .First.GetAttributeAsync("value");
        await choice.SelectOptionAsync(value!);
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-move-confirm]").ClickAsync(),
            response =>
                response.Url.EndsWith("/place", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task ShouldListLeftoversAsync(string day, string title, string cooked)
    {
        var meal = DayOf(day)
            .Locator("[data-planned-meal][data-kind='Leftovers']")
            .Filter(new() { HasText = $"Leftovers of {title}" });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-leftovers-of]"))
            .ToContainTextAsync($"Cooked on {cooked}");
    }

    public async Task ShouldNotOfferLeftoversMoveAsync(string title, string day)
    {
        await ChooseFromMenuAsync(LeftoversOf(title), "planned-move");
        await Expect(Dialog.Locator("[data-plan-move-form]")).ToBeVisibleAsync();
        await Expect(Dialog.Locator("[data-plan-move-day] option").Filter(new() { HasText = day }))
            .ToHaveCountAsync(0);
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task ShouldListForEveryoneAsync(string day, string title)
    {
        var meal = DayOf(day).Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-eaters]")).ToHaveCountAsync(0);
    }

    public async Task ShouldListAtScaleAsync(string day, string title, string scale)
    {
        var meal = DayOf(day).Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-scale]")).ToHaveTextAsync(scale);
    }

    public async Task ShouldListNoMealsAsync(string day) =>
        await Expect(DayOf(day).Locator("[data-planned-meal]")).ToHaveCountAsync(0);

    public async Task ShouldSayPlannedForAsync(string day) =>
        await Expect(device.Page.Locator("[data-recipe-planned]"))
            .ToContainTextAsync($"Planned for {day}");

    public async Task ShouldWarnAsync(string title, string warning) =>
        await Expect(
                MealOf(title).Locator("[data-planned-conflict]").Filter(new() { HasText = warning })
            )
            .ToHaveCountAsync(1);

    public async Task ShouldNotWarnAsync(string title)
    {
        await Expect(MealOf(title)).ToBeVisibleAsync();
        await Expect(MealOf(title).Locator("[data-planned-conflicts]")).ToHaveCountAsync(0);
    }

    public async Task ShouldSayTheWarningsAreNoPromiseAsync() =>
        await Expect(Page.Locator("[data-plan-conflicts-limit]"))
            .ToContainTextAsync("not a promise of safety");

    public async Task TakeAnEaterOffAsync(string title, string eater)
    {
        await ChooseFromMenuAsync(MealOf(title), "planned-edit");
        await Dialog.GetByRole(AriaRole.Checkbox, new() { Name = eater }).ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => Dialog.Locator("[data-plan-edit-save]").ClickAsync(),
            response =>
                response.Url.Contains("/meals/", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    private async Task ChooseFromMenuAsync(ILocator meal, string hook)
    {
        await meal.GetByRole(AriaRole.Button, new() { Name = "More for" }).ClickAsync();
        await device.Page.Locator($"[role='menuitem'][data-{hook}]").ClickAsync();
    }

    private static Task<bool> IsFocusedAsync(ILocator item) =>
        item.EvaluateAsync<bool>("element => element === document.activeElement");

    private ILocator ProposedToday(string date) =>
        Dialog.Locator($"[data-plan-proposed-day][data-day='{date}']");

    private ILocator Today => Page.Locator("[data-plan-day][data-today]");

    private ILocator DayOf(string day) =>
        Page.Locator("[data-plan-day]")
            .Filter(new() { Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = day }) });

    private ILocator RecipeMealOf(string title) =>
        Page.Locator("[data-planned-meal][data-kind='Recipe']").Filter(new() { HasText = title });

    private ILocator LeftoversOf(string title) =>
        Page.Locator("[data-planned-meal][data-kind='Leftovers']")
            .Filter(new() { HasText = $"Leftovers of {title}" });

    private ILocator MealOf(string title) =>
        Page.Locator("[data-planned-meal]").Filter(new() { HasText = title });
}
