using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PlanScreen(Device device)
{
    private ILocator Page => device.Page.Locator("[data-plan-page]");

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    private ILocator DinnerPanel =>
        Dialog.Filter(new() { Has = device.Page.Locator("[data-dinner-panel]") });

    private ILocator SuggestPanel =>
        Dialog.Filter(new() { Has = device.Page.Locator("[data-suggest-panel]") });

    private ILocator ShopPanel =>
        Dialog.Filter(new() { Has = device.Page.Locator("[data-plan-shop-dialog]") });

    private ILocator MoveDialog =>
        Dialog.Filter(new() { Has = device.Page.Locator("[data-plan-move-form]") });

    private ILocator LeftoversDialog =>
        Dialog.Filter(new() { Has = device.Page.Locator("[data-plan-leftovers-form]") });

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

    /// <summary>Opens Shop for this week and waits for what its ticked dinners need.</summary>
    public async Task ChooseWhatToBuyAsync()
    {
        await Page.Locator("[data-plan-shop]").ClickAsync();
        await Expect(ShopPanel.Locator("[data-plan-shop-things]"))
            .ToHaveAttributeAsync("aria-busy", "false");
    }

    public Task ShouldSayBeforeAddingAsync(string words) =>
        Expect(ShopPanel.Locator("[data-plan-shop-left-out]")).ToHaveTextAsync(words);

    public async Task UntickTheThingAsync(string name)
    {
        var box = ShopPanel
            .Locator("[data-plan-shop-thing]")
            .Filter(new() { HasText = name })
            .GetByRole(AriaRole.Checkbox);
        await box.ClickAsync();
        await Expect(box).Not.ToBeCheckedAsync();
    }

    public async Task AddTheChosenThingsAsync()
    {
        var confirm = ShopPanel.Locator("[data-plan-shop-confirm]");
        await Expect(confirm).ToBeEnabledAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.EndsWith("/shopping-list", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Toasts.ShouldSayAsync(device, "on the shopping list.");
        await Expect(ShopPanel).ToBeHiddenAsync();
    }

    public Task AddRecipeAsync(string title, string day) => AddRecipeOnAsync(title, FindDay(day));

    /// <summary>Adds a recipe to the day the page marks as today.</summary>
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
        await Expect(FindMeal(title).Locator("[data-planned-ask]")).ToBeVisibleAsync();

    public async Task ShouldNotAskHowItWentAsync(string title) =>
        await Expect(FindMeal(title).Locator("[data-planned-ask]")).ToHaveCountAsync(0);

    public async Task ChooseToRecordAsync(string title)
    {
        await FindMeal(title).Locator("[data-planned-record]").ClickAsync();
        await Expect(device.Page.Locator("[data-cook-log-form] [data-verdict-eater]"))
            .ToHaveCountAsync(2);
    }

    public async Task ShouldShowCookedAsync(string title) =>
        await Expect(FindMeal(title).Locator("[data-planned-cooked]")).ToBeVisibleAsync();

    public async Task ShouldShowVerdictAsync(string title, string verdict, string eater) =>
        await Expect(
                FindMeal(title)
                    .Locator($"[data-planned-verdict][data-verdict='{verdict}']")
                    .Filter(new() { HasText = eater })
            )
            .ToHaveCountAsync(1);

    /// <summary>Opens Suggest a dinner and asks for every empty day of the week.</summary>
    public async Task SuggestMealsAsync()
    {
        await OpenSuggestPanelAsync();
        var every = SuggestPanel.Locator("[data-suggest-every]");
        if (await every.CountAsync() > 0)
            await every.ClickAsync();
        await WaitForSuggestionsAsync();
    }

    private List<string> _shown = [];

    public async Task SuggestMealsForTheFirstDaysAsync(int days, int leftoversNights)
    {
        await OpenSuggestPanelAsync();
        var chips = SuggestPanel.Locator("[data-suggest-day-chip]");
        for (var index = 1; index < days; index++)
            await chips.Nth(index).ClickAsync();
        await SuggestPanel
            .Locator("[data-plan-suggest-leftovers] select")
            .SelectOptionAsync(leftoversNights.ToString());
        await WaitForSuggestionsAsync();
    }

    public async Task ShouldSuggestMealsAndLeftoversAsync(int meals, int leftovers)
    {
        var days = SuggestPanel.Locator("[data-suggest-day]");
        await Expect(days).ToHaveCountAsync(meals);
        await Expect(days.Filter(new() { Has = device.Page.Locator("[data-suggest-double]") }))
            .ToHaveCountAsync(leftovers);
    }

    public async Task AskForOtherSuggestionsAsync()
    {
        _shown = [.. await SuggestPanel.Locator("[data-suggest-title]").AllInnerTextsAsync()];
        await device.Page.RunAndWaitForResponseAsync(
            () => SuggestPanel.Locator("[data-suggest-others]").ClickAsync(),
            IsProposal
        );
        await WaitForSuggestionsAsync();
    }

    public async Task ShouldSuggestOnlyOtherMealsAsync()
    {
        var now = await SuggestPanel.Locator("[data-suggest-title]").AllInnerTextsAsync();
        await Assert.That(now).IsNotEmpty();
        await Assert.That(now.Intersect(_shown)).IsEmpty();
    }

    public async Task ShouldListLeftoversMealsAsync(int count) =>
        await Expect(Page.Locator("[data-planned-leftovers-of]")).ToHaveCountAsync(count);

    public async Task ShouldListRecipeMealsAsync(int count) =>
        await Expect(Page.Locator("[data-planned-meal][data-kind='Recipe']"))
            .ToHaveCountAsync(count);

    public async Task SuggestMealsForTodayWithoutAsync(string eater, int minutes)
    {
        await OpenSuggestPanelAsync();
        await SuggestPanel
            .Locator("[data-suggest-eater]")
            .Filter(new() { HasText = eater })
            .ClickAsync();
        await SuggestPanel.Locator($"[data-suggest-time][data-minutes='{minutes}']").ClickAsync();
        await WaitForSuggestionsAsync();
    }

    public async Task ShouldListTodayForOnlyAsync(string title, string eater)
    {
        var meal = Today.Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal.Locator("[data-planned-eaters]")).ToHaveTextAsync($"Eating: {eater}");
    }

    public async Task ShouldSuggestForTodayAsync(string title, string reason)
    {
        var first = FindSuggestedDay(await ReadTodayDateAsync())
            .Locator("[data-suggest-dish]")
            .First;
        await Expect(first).ToContainTextAsync(title);
        await Expect(first.Locator("[data-suggest-reason]").Filter(new() { HasText = reason }))
            .ToHaveCountAsync(1);
    }

    public async Task ShouldSuggestAsync(string title, string reason)
    {
        var dish = SuggestPanel
            .Locator("[data-suggest-dish]")
            .Filter(new() { HasText = title })
            .First;
        await Expect(dish.Locator("[data-suggest-reason]").Filter(new() { HasText = reason }))
            .ToHaveCountAsync(1);
    }

    public async Task ShouldListMealAsync(string title) =>
        await Expect(Page.Locator("[data-planned-meal]").Filter(new() { HasText = title }))
            .ToHaveCountAsync(1);

    public async Task ShouldNotSuggestForTodayAsync(string title)
    {
        var day = FindSuggestedDay(await ReadTodayDateAsync());
        await Expect(day).ToBeVisibleAsync();
        await Expect(day.Filter(new() { HasText = title })).ToHaveCountAsync(0);
    }

    public async Task ShouldSayLeftOutAsync(int count) =>
        await Expect(SuggestPanel.Locator("[data-plan-suggest-left-out]"))
            .ToHaveAttributeAsync("data-count", count.ToString());

    /// <summary>Adds the first dish of each suggested day, then closes the panel.</summary>
    public async Task AddTheSuggestedMealsAsync()
    {
        var all = SuggestPanel.Locator("[data-suggest-add-all]");
        var add =
            await all.CountAsync() > 0 ? all : SuggestPanel.Locator("[data-suggest-add]").First;
        await device.Page.RunAndWaitForResponseAsync(
            () => add.ClickAsync(),
            response =>
                response.Url.EndsWith("/proposal/accepted", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await ClosePanelAsync(SuggestPanel);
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

    public async Task<string> ReadTodayDateAsync() => (await Today.GetAttributeAsync("data-date"))!;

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

    public async Task AddUnlinkedLeftoversAsync(string day)
    {
        await FindDay(day).Locator("[data-plan-add]").ClickAsync();
        await RunAndWaitForNewMealAsync(() =>
            Dialog.Locator("[data-plan-add-leftovers]").ClickAsync()
        );
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task AddSomethingElseAsync(string title, string day)
    {
        await FindDay(day).Locator("[data-plan-add]").ClickAsync();
        await Dialog.Locator("[data-plan-add-custom]").ClickAsync();
        var form = device.Page.Locator("[data-plan-custom-form]");
        await form.GetByLabel("What is it?").FillAsync(title);
        await RunAndWaitForNewMealAsync(() =>
            device.Page.Locator("[data-plan-custom-confirm]").ClickAsync()
        );
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    public async Task MoveWithTheKeyboardAsync(string title, string day)
    {
        await FindMeal(title).Locator("[data-meal-button]").FocusAsync();
        await device.Page.Keyboard.PressAsync("Enter");
        await DinnerPanel.Locator("[data-dinner-move]").FocusAsync();
        await device.Page.Keyboard.PressAsync("Enter");
        var choice = MoveDialog.GetByLabel("Day", new() { Exact = true });
        await choice.FocusAsync();
        await device.Page.Keyboard.TypeAsync(day);
        await device.Page.RunAndWaitForResponseAsync(
            async () =>
            {
                await MoveDialog.Locator("[data-plan-move-confirm]").FocusAsync();
                await device.Page.Keyboard.PressAsync("Enter");
            },
            response =>
                response.Url.EndsWith("/place", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(MoveDialog).ToBeHiddenAsync();
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(DinnerPanel).ToBeHiddenAsync();
    }

    public async Task DragFromTheShelfAsync(string title, string day) =>
        await RunAndWaitForNewMealAsync(() =>
            FindCard(title).DragToAsync(FindDay(day).Locator("[data-plan-add]"))
        );

    public async Task HoldAndTapAsync(string title, string day)
    {
        await FindCard(title).TapAsync();
        await Expect(FindCard(title)).ToHaveAttributeAsync("aria-pressed", "true");
        await RunAndWaitForNewMealAsync(() => FindDay(day).Locator("[data-plan-add]").TapAsync());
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
        await OpenMealAsync(FindRecipeMeal(title));
        await DinnerPanel.Locator("[data-dinner-leftovers]").ClickAsync();
        var choice = LeftoversDialog.Locator("[data-plan-leftovers-day] select");
        var value = await choice
            .Locator("option")
            .Filter(new() { HasText = day })
            .First.GetAttributeAsync("value");
        await choice.SelectOptionAsync(value!);
        if (keepScale)
            await LeftoversDialog
                .Locator("[data-plan-leftovers-keep-scale]")
                .GetByRole(AriaRole.Checkbox)
                .ClickAsync();
        await RunAndWaitForNewMealAsync(() =>
            LeftoversDialog.Locator("[data-plan-leftovers-confirm]").ClickAsync()
        );
        await Expect(LeftoversDialog).ToBeHiddenAsync();
        await ClosePanelAsync(DinnerPanel);
    }

    public async Task MoveLeftoversAsync(string title, string day)
    {
        await OpenMealAsync(FindLeftovers(title));
        await DinnerPanel.Locator("[data-dinner-move]").ClickAsync();
        var choice = MoveDialog.GetByLabel("Day", new() { Exact = true });
        var value = await choice
            .Locator("option")
            .Filter(new() { HasText = day })
            .First.GetAttributeAsync("value");
        await choice.SelectOptionAsync(value!);
        await device.Page.RunAndWaitForResponseAsync(
            () => MoveDialog.Locator("[data-plan-move-confirm]").ClickAsync(),
            response =>
                response.Url.EndsWith("/place", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(MoveDialog).ToBeHiddenAsync();
        await ClosePanelAsync(DinnerPanel);
    }

    public async Task ShouldListLeftoversAsync(string day, string title, string cooked)
    {
        var meal = FindDay(day)
            .Locator("[data-planned-meal][data-kind='Leftovers']")
            .Filter(new() { HasText = $"Leftovers of {title}" });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-leftovers-of]"))
            .ToContainTextAsync($"Cooked on {cooked}");
    }

    public async Task ShouldNotOfferLeftoversMoveAsync(string title, string day)
    {
        await OpenMealAsync(FindLeftovers(title));
        await DinnerPanel.Locator("[data-dinner-move]").ClickAsync();
        await Expect(MoveDialog).ToBeVisibleAsync();
        await Expect(
                MoveDialog.Locator("[data-plan-move-day] option").Filter(new() { HasText = day })
            )
            .ToHaveCountAsync(0);
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(MoveDialog).ToBeHiddenAsync();
        await ClosePanelAsync(DinnerPanel);
    }

    public async Task ShouldListForEveryoneAsync(string day, string title)
    {
        var meal = FindDay(day).Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-eaters]")).ToHaveCountAsync(0);
    }

    public async Task ShouldListAtScaleAsync(string day, string title, string scale)
    {
        var meal = FindDay(day).Locator("[data-planned-meal]").Filter(new() { HasText = title });
        await Expect(meal).ToBeVisibleAsync();
        await Expect(meal.Locator("[data-planned-scale]")).ToHaveTextAsync(scale);
    }

    public async Task ShouldListNoMealsAsync(string day) =>
        await Expect(FindDay(day).Locator("[data-planned-meal]")).ToHaveCountAsync(0);

    public async Task ShouldSayPlannedForAsync(string day) =>
        await Expect(device.Page.Locator("[data-recipe-planned]"))
            .ToContainTextAsync($"Planned for {day}");

    public async Task ShouldWarnAsync(string title, string warning)
    {
        await Expect(FindMeal(title).Locator("[data-meal-warning]")).ToHaveCountAsync(1);
        await OpenMealAsync(FindMeal(title));
        await Expect(
                DinnerPanel.Locator("[data-planned-conflict]").Filter(new() { HasText = warning })
            )
            .ToHaveCountAsync(1);
        await ClosePanelAsync(DinnerPanel);
    }

    public async Task ShouldNotWarnAsync(string title)
    {
        await Expect(FindMeal(title)).ToBeVisibleAsync();
        await Expect(FindMeal(title).Locator("[data-meal-warning]")).ToHaveCountAsync(0);
    }

    public async Task TakeAnEaterOffAsync(string title, string eater)
    {
        await OpenMealAsync(FindMeal(title));
        await device.Page.RunAndWaitForResponseAsync(
            () =>
                DinnerPanel
                    .Locator("[data-dinner-eater]")
                    .Filter(new() { HasText = eater })
                    .ClickAsync(),
            response =>
                response.Url.Contains("/meals/", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await ClosePanelAsync(DinnerPanel);
    }

    private async Task OpenMealAsync(ILocator meal)
    {
        await meal.Locator("[data-meal-button]").ClickAsync();
        await Expect(DinnerPanel).ToBeVisibleAsync();
    }

    private async Task OpenSuggestPanelAsync()
    {
        await Page.Locator("[data-plan-suggest]").ClickAsync();
        await Expect(SuggestPanel).ToBeVisibleAsync();
    }

    private async Task WaitForSuggestionsAsync()
    {
        await Expect(SuggestPanel.Locator("[data-suggest-results]"))
            .ToHaveAttributeAsync("aria-busy", "false");
        await Expect(SuggestPanel.Locator("[data-suggest-dish]").First).ToBeVisibleAsync();
    }

    private static async Task ClosePanelAsync(ILocator panel)
    {
        await panel.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(panel).ToBeHiddenAsync();
    }

    private Task RunAndWaitForNewMealAsync(Func<Task> act) =>
        device.Page.RunAndWaitForResponseAsync(act, response =>
            response.Url.EndsWith("/meals", StringComparison.Ordinal)
            && response.Request.Method == "POST"
        );

    private static bool IsProposal(IResponse response) =>
        response.Url.EndsWith("/proposal", StringComparison.Ordinal)
        && response.Request.Method == "POST";

    private ILocator FindCard(string title) =>
        Page.Locator("[data-plan-card]").Filter(new() { HasText = title });

    private ILocator FindSuggestedDay(string date) =>
        SuggestPanel.Locator($"[data-suggest-day][data-day='{date}']");

    private ILocator Today => Page.Locator("[data-plan-day][data-today]");

    private ILocator FindDay(string day) =>
        Page.Locator("[data-plan-day]")
            .Filter(new() { Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = day }) });

    private ILocator FindRecipeMeal(string title) =>
        Page.Locator("[data-planned-meal][data-kind='Recipe']").Filter(new() { HasText = title });

    private ILocator FindLeftovers(string title) =>
        Page.Locator("[data-planned-meal][data-kind='Leftovers']")
            .Filter(new() { HasText = $"Leftovers of {title}" });

    private ILocator FindMeal(string title) =>
        Page.Locator("[data-planned-meal]").Filter(new() { HasText = title });
}
