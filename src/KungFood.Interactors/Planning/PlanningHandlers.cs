using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Live;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Interactors.Models;
using KungFood.Interactors.Recipes;
using KungFood.Interactors.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Planning;

[WolverineHandler]
public static class PlanningHandlers
{
    public static async Task<Result<WeekPlanView>> Handle(
        GetWeekPlan query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var householdId = query.Caller.HouseholdId;
        return Result.Ok(
            await BuildWeekPlanViewAsync(
                await plans.GetAsync(householdId, query.Monday, cancellationToken),
                householdId,
                households,
                eaters,
                recipes,
                photos,
                cookLog,
                foods,
                cancellationToken
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        AddPlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        var sourceScaleGiven =
            command.SourceScaleNumerator is not null || command.SourceScaleDenominator is not null;
        if (!KindFits(command, sourceScaleGiven))
            return Result.Fail<WeekPlanView>(new PlannedMealKindInvalid());
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        Kitchen.Rational? sourceScale = null;
        if (sourceScaleGiven)
        {
            sourceScale = CookLogRules.ParseScale(
                command.SourceScaleNumerator,
                command.SourceScaleDenominator
            );
            if (sourceScale is null)
                return Result.Fail<WeekPlanView>(
                    new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
                );
        }
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        Domain.Recipes.Recipe? recipe = null;
        if (command.RecipeId is { } recipeId)
        {
            recipe = await recipes.FindAsync(householdId, recipeId, cancellationToken);
            if (recipe is null)
                return Result.Fail<WeekPlanView>(new NoSuchRecipe());
        }

        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        var eating = ResolveEaters(command.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<WeekPlanView>();

        var meal = new PlannedMeal(
            Guid.CreateVersion7(),
            command.Day,
            0,
            command.Kind,
            recipe?.Id,
            recipe?.Title,
            command.Kind == PlannedMealKind.Recipe ? scale : Kitchen.Rational.One,
            eating.Value,
            note,
            command.LeftoversOf
        );
        IError? refusal = null;
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                if (WeekPlanRules.CountMealsOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay)
                {
                    refusal = new PlanDayFull(WeekPlanRules.MaxMealsPerDay);
                    return null;
                }
                var added = WeekPlanRules.Add(plan, meal);
                if (command.Kind != PlannedMealKind.Leftovers)
                    return added;
                if (WeekPlanRules.FindLeftoversProblem(added) is { } problem)
                {
                    refusal = ToLeftoversError(problem, false);
                    return null;
                }
                return sourceScale is { } raised
                    ? WeekPlanRules.SetScale(added, command.LeftoversOf!.Value, raised)
                    : added;
            },
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(refusal!)
            : Result.Ok(
                await BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        UpdatePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (
            CookLogRules.ParseScale(command.ScaleNumerator, command.ScaleDenominator)
            is not { } scale
        )
            return Result.Fail<WeekPlanView>(
                new PlannedMealScaleInvalid(CookLogRules.ScalePartMax)
            );
        var note = WeekPlanRules.CleanNote(command.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<WeekPlanView>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        var eating = ResolveEaters(command.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<WeekPlanView>();

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan => WeekPlanRules.Change(plan, command.MealId, scale, eating.Value, note),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        MovePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (!WeekPlanRules.IsInWeek(command.Monday, command.Day))
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(true));
        if (command.Position < 0)
            return Result.Fail<WeekPlanView>(new PlannedPlaceInvalid(false));

        IError refusal = new NoSuchPlannedMeal();
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                if (WeekPlanRules.Find(plan, command.MealId) is not { } meal)
                    return null;
                if (
                    meal.Day != command.Day
                    && WeekPlanRules.CountMealsOn(plan, command.Day) >= WeekPlanRules.MaxMealsPerDay
                )
                {
                    refusal = new PlanDayFull(WeekPlanRules.MaxMealsPerDay);
                    return null;
                }
                var placed = WeekPlanRules.Place(
                    plan,
                    command.MealId,
                    command.Day,
                    command.Position
                );
                if (placed is not null && WeekPlanRules.FindLeftoversProblem(placed) is { } problem)
                {
                    refusal = ToLeftoversError(problem, meal.Kind != PlannedMealKind.Leftovers);
                    return null;
                }
                return placed;
            },
            cancellationToken
        );
        if (kept is null)
            return Result.Fail<WeekPlanView>(refusal);
        return Result.Ok(
            await BuildWeekPlanViewAsync(
                kept,
                householdId,
                households,
                eaters,
                recipes,
                photos,
                cookLog,
                foods,
                cancellationToken
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        RemovePlannedMeal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan => WeekPlanRules.Remove(plan, command.MealId),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        SetPlannedMealSkipped command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));

        var current = await plans.GetAsync(householdId, command.Monday, cancellationToken);
        if (WeekPlanRules.Find(current, command.MealId) is not { } meal)
            return Result.Fail<WeekPlanView>(new NoSuchPlannedMeal());
        if (WeekPlanRules.FindSkipProblem(meal, command.Skipped, command.Today) is { } refusal)
            return Result.Fail<WeekPlanView>(
                refusal == SkipProblem.NotRecipeMeal
                    ? new PlannedMealNotRecipeMeal()
                    : new PlannedMealInTheFuture()
            );
        if (
            command.Skipped
            && (
                await cookLog.ListForPlannedMealsAsync(householdId, [meal.Id], cancellationToken)
            ).Count > 0
        )
            return Result.Fail<WeekPlanView>(new PlannedMealAlreadyRecorded());

        var now = clock.GetUtcNow();
        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
                command.Skipped
                    ? WeekPlanRules.Skip(plan, command.MealId, now)
                    : WeekPlanRules.Unskip(plan, command.MealId),
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new NoSuchPlannedMeal())
            : Result.Ok(
                await BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<WeekAddedToShoppingList>> Handle(
        AddWeekToShoppingList command,
        IWeekPlanRepository plans,
        IShoppingListRepository lists,
        IPantryRepository pantry,
        ILiveNotices notices,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IFoodCatalogue foods,
        IHouseholdRepository households,
        IEaterRepository eaters,
        ICookLogRepository cookLog,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekAddedToShoppingList>(new WeekInvalid(problem));

        var plan = await plans.GetAsync(householdId, command.Monday, cancellationToken);
        if (command.MealIds.Any(id => WeekPlanRules.Find(plan, id) is null))
            return Result.Fail<WeekAddedToShoppingList>(new NoSuchPlannedMeal());

        var catalogue = await foods.GetAsync(cancellationToken);
        var found = await FindMealRecipesAsync(
            plan,
            command.MealIds,
            householdId,
            recipes,
            cancellationToken
        );
        if (found.Count == 0)
            return Result.Fail<WeekAddedToShoppingList>(new NoRecipeMealsToShop());

        var (shares, leftOut) = await BuildRecipeSharesAsync(
            found,
            command.LeaveOutPantry ? await pantry.GetAsync(householdId, cancellationToken) : null,
            command.LeftOut ?? [],
            householdId,
            recipes,
            catalogue,
            cancellationToken
        );
        var shopped = WeekShopping.FindMealScales(
            plan,
            command.MealIds,
            [.. found.Select(f => f.Recipe.Id)]
        );

        var now = clock.GetUtcNow();
        IReadOnlyList<Guid> replaced = [];
        var kept = await lists.UpdateAsync(
            householdId,
            list =>
            {
                replaced =
                [
                    .. shares
                        .Select(s => s.RecipeId)
                        .Where(id => ShoppingListRules.HasRecipe(list, id)),
                ];
                return ShoppingListRules.ReplaceRecipes(list, shares, now);
            },
            cancellationToken
        );
        await notices.NotifyChangedAsync(
            householdId,
            LiveEntity.ShoppingList,
            kept!.Version,
            cancellationToken
        );

        var marked = await plans.UpdateAsync(
            householdId,
            command.Monday,
            week => WeekPlanRules.MarkAddedToShopping(week, now, shopped),
            cancellationToken
        );
        return Result.Ok(
            new WeekAddedToShoppingList(
                shares.Count,
                replaced,
                kept.Version,
                await BuildWeekPlanViewAsync(
                    marked!,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                ),
                leftOut
            )
        );
    }

    public static async Task<Result<WeekShoppingPreview>> Handle(
        PreviewWeekOnShoppingList query,
        IWeekPlanRepository plans,
        IShoppingListRepository lists,
        IPantryRepository pantry,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekShoppingPreview>(new WeekInvalid(problem));

        var plan = await plans.GetAsync(householdId, query.Monday, cancellationToken);
        if (query.MealIds.Any(id => WeekPlanRules.Find(plan, id) is null))
            return Result.Fail<WeekShoppingPreview>(new NoSuchPlannedMeal());
        Recipe? held = null;
        if (query.RecipeId is { } heldId)
        {
            held = await recipes.FindAsync(householdId, heldId, cancellationToken);
            if (held is null)
                return Result.Fail<WeekShoppingPreview>(new NoSuchRecipe());
        }

        var catalogue = await foods.GetAsync(cancellationToken);
        var kept = await pantry.GetAsync(householdId, cancellationToken);
        var leaveOutFrom = query.LeaveOutPantry ? kept : null;
        var (shares, leftOut) = await BuildRecipeSharesAsync(
            await FindMealRecipesAsync(
                plan,
                query.MealIds,
                householdId,
                recipes,
                cancellationToken
            ),
            leaveOutFrom,
            [],
            householdId,
            recipes,
            catalogue,
            cancellationToken
        );

        var now = clock.GetUtcNow();
        var before = await lists.GetAsync(householdId, cancellationToken);
        var withWeek = ShoppingListRules.ReplaceRecipes(before, shares, now);
        var withRecipe = withWeek;
        if (held is not null)
        {
            var (heldShares, _) = await BuildRecipeSharesAsync(
                [(held, Rational.One)],
                leaveOutFrom,
                [],
                householdId,
                recipes,
                catalogue,
                cancellationToken
            );
            withRecipe = ShoppingListRules.ReplaceRecipes(withWeek, heldShares, now);
        }

        return Result.Ok(
            new WeekShoppingPreview(
                ShoppingListRules.BuildView(withRecipe, catalogue),
                ShoppingListRules.FindSameItems(
                    withWeek,
                    ShoppingListRules.FindChangedItems(before, withWeek, catalogue),
                    withRecipe
                ),
                ShoppingListRules.FindChangedItems(withWeek, withRecipe, catalogue),
                ShoppingListRules.GroupThingsToBuy(
                    [.. shares.SelectMany(s => s.Entries)],
                    catalogue
                ),
                PantryRules.FindOnHandFoods(kept).Count > 0
                    || PantryRules.FindOnHandOwnKeys(kept).Count > 0,
                leftOut
            )
        );
    }

    public static async Task<Result<WeekWishes>> Handle(
        ReadWeekWishes query,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekWishes>(new WeekInvalid(problem));
        if (!WeekWishReading.TextFits(query.Text))
            return Result.Fail<WeekWishes>(new WishTextInvalid(WeekWishReading.MaxTextLength));
        if (
            query.Days.Count == 0
            || query.Days.Distinct().Count() != query.Days.Count
            || query.Days.Any(d => !WeekPlanRules.IsInWeek(query.Monday, d))
        )
            return Result.Fail<WeekWishes>(new ProposalDaysInvalid());

        var tags = (await recipes.ListTagsAsync(query.Caller.HouseholdId, cancellationToken))
            .Select(t => t.Label)
            .ToList();
        var asked = await models.AskAsync<WeekWishesAnswer>(
            query.Caller,
            ModelCapability.ReadWeekWishes,
            WeekWishPrompt.Instructions,
            WeekWishPrompt.BuildInput(query.Text, tags, query.Days),
            cancellationToken
        );
        if (asked.IsFailed)
            return asked.ToResult<WeekWishes>();

        return Result.Ok(
            WeekWishReading.Read(
                query.Text,
                asked.Value.Value,
                tags,
                query.Days,
                await foods.GetAsync(cancellationToken)
            )
        );
    }

    public static async Task<Result<PlanningContext>> Handle(
        GetPlanningContext query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<PlanningContext>(new WeekInvalid(problem));

        var householdId = query.Caller.HouseholdId;
        return Result.Ok(
            PlanningContextRules.From(
                new PlanningContextFacts(
                    await plans.GetAsync(householdId, query.Monday, cancellationToken),
                    query.Today,
                    await ReadRosterAsync(householdId, households, eaters, cancellationToken),
                    await recipes.ListAsync(householdId, cancellationToken: cancellationToken),
                    await cookLog.ListLastCookedAsync(householdId, cancellationToken),
                    await cookLog.ListRecentVerdictsAsync(householdId, cancellationToken),
                    await pantry.GetAsync(householdId, cancellationToken),
                    await foods.GetAsync(cancellationToken),
                    await recipes.ListTagsAsync(householdId, cancellationToken)
                )
            )
        );
    }

    public static async Task<Result<WeekProposal>> Handle(
        ProposeWeek query,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IPantryRepository pantry,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(query.Monday) is { } problem)
            return Result.Fail<WeekProposal>(new WeekInvalid(problem));
        if (query.Days is not null && !WeekProposer.DaysFit(query.Monday, query.Days, query.Today))
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (query.Without.Count > WeekProposer.MaxWithout)
            return Result.Fail<WeekProposal>(new ProposalWithoutTooLong(WeekProposer.MaxWithout));

        var thisWeek = await plans.GetAsync(householdId, query.Monday, cancellationToken);
        var days = query.Days ?? WeekProposer.FindEmptyDays(thisWeek, query.Today);
        var asked = query.Nights ?? [];
        if (
            asked.Select(n => n.Day).Distinct().Count() != asked.Count
            || asked.Any(n => !days.Contains(n.Day))
        )
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (asked.Any(n => n.BudgetMinutes is { } minutes && !NightRules.BudgetFits(minutes)))
            return Result.Fail<WeekProposal>(
                new ProposalBudgetInvalid(NightRules.MinBudget, NightRules.MaxBudget)
            );
        var cooking = Math.Max(days.Count - 1, 0);
        if (query.LeftoversNights < 0 || query.LeftoversNights > cooking)
            return Result.Fail<WeekProposal>(new ProposalLeftoversInvalid(cooking));
        var locked = query.Locked ?? [];
        if (
            locked.Select(l => l.Day).Distinct().Count() != locked.Count
            || locked.Any(l => !days.Contains(l.Day))
        )
            return Result.Fail<WeekProposal>(new ProposalDaysInvalid());
        if (
            locked.Select(l => l.RecipeId).Distinct().Count() != locked.Count
            || locked.Any(l => thisWeek.Meals.Any(m => m.RecipeId == l.RecipeId))
        )
            return Result.Fail<WeekProposal>(
                new ProposalPicksInvalid(ProposalPicksProblem.RecipeRepeated)
            );
        var preferences = query.Preferences ?? [];
        if (
            WeekPreferenceRules.FindProblem(preferences, days, [.. locked.Select(l => l.Day)]) is
            { } preferenceProblem
        )
            return Result.Fail<WeekProposal>(new ProposalPreferenceInvalid(preferenceProblem));
        var resolved = await ResolvePreferencesAsync(
            householdId,
            preferences,
            recipes,
            foods,
            cancellationToken
        );
        if (resolved.IsFailed)
            return resolved.ToResult<WeekProposal>();
        if (days.Count == 0)
            return Result.Ok(new WeekProposal([]));

        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        List<ProposalNight> nights = [];
        foreach (var day in days)
        {
            var night = asked.FirstOrDefault(n => n.Day == day);
            var eating = ResolveEaters(night?.EaterIds, roster);
            if (eating.IsFailed)
                return eating.ToResult<WeekProposal>();
            nights.Add(
                new ProposalNight(
                    day,
                    [.. roster.Where(e => eating.Value.Contains(e.Id))],
                    night?.BudgetMinutes
                )
            );
        }

        var lastWeek = await plans.GetAsync(
            householdId,
            query.Monday.AddDays(-7),
            cancellationToken
        );
        var listed = await recipes.ListAsync(householdId, cancellationToken: cancellationToken);
        if (locked.Any(l => listed.All(r => r.Id != l.RecipeId)))
            return Result.Fail<WeekProposal>(new NoSuchRecipe());
        var lastCooked = await cookLog.ListLastCookedAsync(householdId, cancellationToken);
        var verdicts = await ListVerdictsAsync(householdId, roster, cookLog, cancellationToken);
        var catalogue = await foods.GetAsync(cancellationToken);
        var lines = await recipes.ListIngredientLinesAsync(householdId, cancellationToken);
        var foodsByRecipe = RecipeFoods.MatchLinesByRecipe(lines, catalogue);
        var foodsToAvoid = LinkedFoods.IncludeLinkedFoods(foodsByRecipe, lines);
        var stocked =
            query.PantryFirst == PantryFirst.Off
                ? null
                : await pantry.GetAsync(householdId, cancellationToken);
        var onHand = stocked is null ? null : PantryRules.FindOnHandFoods(stocked);
        CandidateRecipe[] known =
        [
            .. listed.Select(r => new CandidateRecipe(r.Id, r.Title, r.TotalMinutes, r.Tags)),
        ];

        var faulty = PlanCheck
            .Check(
                [
                    .. locked.Select(l => new PlanCheckMeal(
                        l.Day,
                        l.RecipeId,
                        nights.First(n => n.Day == l.Day).Eaters
                    )),
                ],
                nights
                    .Where(n => n.BudgetMinutes is not null)
                    .ToDictionary(n => n.Day, n => n.BudgetMinutes!.Value),
                new PlanCheckFacts(known, verdicts, foodsToAvoid)
            )
            .Where(m => m.Faults.Count > 0)
            .ToList();
        if (faulty.Count > 0)
            return Result.Fail<WeekProposal>(new LockedPicksRefused(faulty));

        return Result.Ok(
            WeekProposer.Propose(
                new WeekProposalFacts(
                    known,
                    verdicts,
                    lastCooked.ToDictionary(c => c.RecipeId, c => c.LastCookedOn),
                    [
                        .. thisWeek
                            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe)
                            .Select(m => new PlannedRecipe(m.Day, m.RecipeId!.Value)),
                    ],
                    ListPlannedRecipeIds(lastWeek),
                    nights,
                    query.Today,
                    query.Without.ToHashSet(),
                    foodsByRecipe,
                    query.Monday,
                    locked,
                    query.LeftoversNights,
                    resolved.Value,
                    query.PantryFirst,
                    onHand,
                    stocked is null
                        ? null
                        : RecipeFoods.CountUnrecognisedLines(
                            lines,
                            catalogue,
                            PantryRules.FindOnHandOwnKeys(stocked)
                        ),
                    stocked is null ? null : PantryRules.FindOutOfStockFoods(stocked),
                    stocked is null ? null : PantryRules.FindUseByDates(stocked, query.Today),
                    foodsToAvoid
                )
            )
        );
    }

    public static async Task<Result<WeekPlanView>> Handle(
        AcceptWeekProposal command,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (WeekPlanRules.FindWeekProblem(command.Monday) is { } problem)
            return Result.Fail<WeekPlanView>(new WeekInvalid(problem));
        if (
            WeekProposer.ProblemWithPicks(
                [.. command.Picks.Where(p => !p.Leftovers).Select(p => p.RecipeId)],
                command.Picks.Count(p => p.Leftovers),
                command.MaxPicks
            ) is
            { } picks
        )
            return Result.Fail<WeekPlanView>(new ProposalPicksInvalid(picks));

        var listed = (await recipes.ListAsync(householdId, cancellationToken: cancellationToken))
            .Select(r => new CandidateRecipe(r.Id, r.Title, r.TotalMinutes))
            .ToList();
        var titles = listed.ToDictionary(r => r.Id, r => r.Title);
        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        IReadOnlyList<Guid> everyone = [.. roster.Select(e => e.Id)];

        List<ProposalPickRefusal> refusals = [];
        var meals = new PlannedMeal?[command.Picks.Count];
        for (var index = 0; index < command.Picks.Count; index++)
        {
            var pick = command.Picks[index];
            var made = CreateMeal(pick, command.Monday, titles, roster, everyone);
            if (made.IsFailed)
                refusals.Add(new ProposalPickRefusal(index, made.Errors[0]));
            else
                meals[index] = made.Value;
        }
        if (refusals.Count > 0)
            return Result.Fail<WeekPlanView>(new ProposalPicksRefused(refusals));

        var checkedMeals = await CheckMealsAsync(
            householdId,
            [
                .. meals.Select(
                    (m, i) =>
                        new PlanCheckMeal(
                            m!.Day,
                            command.Picks[i].RecipeId,
                            [.. roster.Where(e => m.EaterIds.Contains(e.Id))]
                        )
                ),
            ],
            new Dictionary<DateOnly, int>(),
            listed,
            roster,
            recipes,
            cookLog,
            foods,
            cancellationToken
        );
        var blocked = checkedMeals.Where(m => m.Blocked).ToList();
        if (blocked.Count > 0)
            return Result.Fail<WeekPlanView>(
                new ProposalPicksRefused([
                    .. blocked.Select(m => new ProposalPickRefusal(
                        m.Index,
                        new PickHasAllergyConflict(m)
                    )),
                ])
            );

        var kept = await plans.UpdateAsync(
            householdId,
            command.Monday,
            plan =>
            {
                var held = command
                    .Picks.Select(p => p.Day)
                    .Distinct()
                    .ToDictionary(day => day, day => WeekPlanRules.CountMealsOn(plan, day));
                foreach (
                    var index in Enumerable
                        .Range(0, meals.Length)
                        .OrderBy(i => command.Picks[i].Leftovers)
                )
                {
                    var meal = meals[index]!;
                    if (held[meal.Day]++ >= WeekPlanRules.MaxMealsPerDay)
                        refusals.Add(
                            new ProposalPickRefusal(
                                index,
                                new PlanDayFull(WeekPlanRules.MaxMealsPerDay)
                            )
                        );
                    else if (!command.Picks[index].Leftovers)
                        plan = WeekPlanRules.Add(plan, meal);
                    else
                    {
                        var source = FindLeftoversSource(
                            plan,
                            command.Picks[index].RecipeId,
                            meal.Day
                        );
                        if (source.IsFailed)
                            refusals.Add(new ProposalPickRefusal(index, source.Errors[0]));
                        else
                            plan = WeekPlanRules.Add(
                                plan,
                                meal with
                                {
                                    LeftoversOf = source.Value,
                                }
                            );
                    }
                }
                return refusals.Count > 0 ? null : plan;
            },
            cancellationToken
        );
        return kept is null
            ? Result.Fail<WeekPlanView>(new ProposalPicksRefused(refusals))
            : Result.Ok(
                await BuildWeekPlanViewAsync(
                    kept,
                    householdId,
                    households,
                    eaters,
                    recipes,
                    photos,
                    cookLog,
                    foods,
                    cancellationToken
                )
            );
    }

    public static async Task<Result<IReadOnlyList<CheckedMeal>>> Handle(
        CheckMealPicks query,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            WeekProposer.ProblemWithPicks(
                [.. query.Picks.Where(p => !p.Leftovers).Select(p => p.RecipeId)],
                query.Picks.Count(p => p.Leftovers),
                query.MaxPicks
            ) is
            { } picks
        )
            return Result.Fail<IReadOnlyList<CheckedMeal>>(new ProposalPicksInvalid(picks));
        if (query.Budgets.Select(b => b.Day).Distinct().Count() != query.Budgets.Count)
            return Result.Fail<IReadOnlyList<CheckedMeal>>(new ProposalDaysInvalid());
        if (query.Budgets.Any(b => !NightRules.BudgetFits(b.Minutes)))
            return Result.Fail<IReadOnlyList<CheckedMeal>>(
                new ProposalBudgetInvalid(NightRules.MinBudget, NightRules.MaxBudget)
            );

        var listed = (await recipes.ListAsync(householdId, cancellationToken: cancellationToken))
            .Select(r => new CandidateRecipe(r.Id, r.Title, r.TotalMinutes))
            .ToList();
        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        List<PlanCheckMeal> meals = [];
        foreach (var pick in query.Picks)
        {
            if (listed.All(r => r.Id != pick.RecipeId))
                return Result.Fail<IReadOnlyList<CheckedMeal>>(new NoSuchRecipe());
            var eating = ResolveEaters(pick.EaterIds, roster);
            if (eating.IsFailed)
                return eating.ToResult<IReadOnlyList<CheckedMeal>>();
            meals.Add(
                new PlanCheckMeal(
                    pick.Day,
                    pick.RecipeId,
                    [.. roster.Where(e => eating.Value.Contains(e.Id))]
                )
            );
        }

        return Result.Ok(
            await CheckMealsAsync(
                householdId,
                meals,
                query.Budgets.ToDictionary(b => b.Day, b => b.Minutes),
                listed,
                roster,
                recipes,
                cookLog,
                foods,
                cancellationToken
            )
        );
    }

    public static async Task<Result<DateOnly?>> Handle(
        GetNextPlannedDay query,
        IWeekPlanRepository plans,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<DateOnly?>(new NoSuchRecipe());

        return Result.Ok(
            await plans.FindNextPlannedDateAsync(
                householdId,
                query.RecipeId,
                query.From,
                cancellationToken
            )
        );
    }

    /// <summary>The recipes of the named meals that the household still has, each at the sum of its meals' scales.</summary>
    private static async Task<IReadOnlyList<(Recipe Recipe, Rational Scale)>> FindMealRecipesAsync(
        WeekPlan plan,
        IReadOnlyList<Guid> mealIds,
        Guid householdId,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var found = new List<(Recipe Recipe, Rational Scale)>();
        foreach (var share in WeekShopping.SumRecipeScales(plan, mealIds))
            if (
                await recipes.FindAsync(householdId, share.RecipeId, cancellationToken) is
                { } recipe
            )
                found.Add((recipe, share.Scale));
        return found;
    }

    /// <summary>
    /// Each recipe's entries for the list, less the lines named and those <paramref name="leaveOutFrom"/> covers, with the foods on hand
    /// that were left out. A null pantry covers nothing.
    /// </summary>
    private static async Task<(
        IReadOnlyList<(Guid RecipeId, IReadOnlyList<ShoppingEntry> Entries)> Shares,
        IReadOnlyList<LeftOutFood> LeftOut
    )> BuildRecipeSharesAsync(
        IReadOnlyList<(Recipe Recipe, Rational Scale)> found,
        HouseholdPantry? leaveOutFrom,
        IReadOnlyList<Guid> leftOutLineIds,
        Guid householdId,
        IRecipeRepository recipes,
        FoodCatalogue catalogue,
        CancellationToken cancellationToken
    )
    {
        var linked = await LinkedRecipesToShop.ReadAsync(
            recipes,
            householdId,
            found.Select(f => f.Recipe),
            cancellationToken
        );
        var covered = leaveOutFrom is null
            ? WeekLeftOut.Nothing
            : WeekPantry.FindLeftOutLines(
                found.Select(f => f.Recipe),
                linked,
                catalogue,
                leaveOutFrom
            );
        return (
            [
                .. found.Select(f =>
                    (
                        f.Recipe.Id,
                        ShoppingEntries.FromRecipe(
                            f.Recipe,
                            f.Scale,
                            (covered.LineIds.GetValueOrDefault(f.Recipe.Id) ?? new HashSet<Guid>())
                                .Union(leftOutLineIds)
                                .ToHashSet(),
                            linked,
                            catalogue
                        )
                    )
                ),
            ],
            covered.Foods
        );
    }

    private static async Task<IReadOnlyList<CheckedMeal>> CheckMealsAsync(
        Guid householdId,
        IReadOnlyList<PlanCheckMeal> meals,
        IReadOnlyDictionary<DateOnly, int> budgets,
        IReadOnlyList<CandidateRecipe> listed,
        IReadOnlyList<Eater> roster,
        IRecipeRepository recipes,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    ) =>
        PlanCheck.Check(
            meals,
            budgets,
            new PlanCheckFacts(
                listed,
                await ListVerdictsAsync(householdId, roster, cookLog, cancellationToken),
                await RecipeFoodsToCheck.ReadAsync(
                    householdId,
                    roster,
                    [.. meals.Select(m => m.RecipeId).Distinct()],
                    recipes,
                    foods,
                    cancellationToken
                )
            )
        );

    private static async Task<IReadOnlyList<ProposalVerdict>> ListVerdictsAsync(
        Guid householdId,
        IReadOnlyList<Eater> roster,
        ICookLogRepository cookLog,
        CancellationToken cancellationToken
    )
    {
        var names = roster.ToDictionary(e => e.Id, e => e.Name);
        return
        [
            .. (await cookLog.ListRecentVerdictsAsync(householdId, cancellationToken))
                .Where(v => names.ContainsKey(v.EaterId))
                .GroupBy(v => (v.RecipeId, v.EaterId))
                .Select(g => new ProposalVerdict(
                    g.Key.RecipeId,
                    g.Key.EaterId,
                    names[g.Key.EaterId],
                    g.First().Verdict,
                    g.Skip(1).FirstOrDefault()?.Verdict
                )),
        ];
    }

    /// <summary>Resolves each preference's tag to the household's spelling and its food to the catalogue's.</summary>
    private static async Task<Result<IReadOnlyList<WeekPreference>>> ResolvePreferencesAsync(
        Guid householdId,
        IReadOnlyList<WeekPreference> preferences,
        IRecipeRepository recipes,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var tags = preferences.Any(p => p.Meal?.Type == MealKindType.Tag)
            ? await recipes.ListTagsAsync(householdId, cancellationToken)
            : [];
        var catalogue = preferences.Any(p => p.FoodId is not null)
            ? await foods.GetAsync(cancellationToken)
            : null;
        List<WeekPreference> resolved = [];
        foreach (var p in preferences)
        {
            var preference = p;
            if (p.Meal is { Type: MealKindType.Tag } kind)
            {
                var key = TagKey.BuildTagKey(kind.Tag!);
                if (tags.FirstOrDefault(t => TagKey.BuildTagKey(t.Label) == key) is not { } tag)
                    return Result.Fail<IReadOnlyList<WeekPreference>>(
                        new ProposalPreferenceInvalid(PreferenceProblem.UnknownTag)
                    );
                preference = p with { Meal = MealKind.FromTag(tag.Label) };
            }
            if (p.FoodId is { } foodId)
            {
                if (catalogue!.Find(foodId) is not { } food)
                    return Result.Fail<IReadOnlyList<WeekPreference>>(
                        new ProposalPreferenceInvalid(PreferenceProblem.UnknownFood)
                    );
                preference = preference with { FoodName = food.Name };
            }
            resolved.Add(preference);
        }
        return Result.Ok<IReadOnlyList<WeekPreference>>(resolved);
    }

    private static HashSet<Guid> ListPlannedRecipeIds(WeekPlan plan) =>
        [.. plan.Meals.Where(m => m.Kind == PlannedMealKind.Recipe).Select(m => m.RecipeId!.Value)];

    private static bool KindFits(AddPlannedMeal command, bool sourceScaleGiven) =>
        command.Kind switch
        {
            PlannedMealKind.Recipe => command.RecipeId is not null
                && command.LeftoversOf is null
                && !sourceScaleGiven,
            PlannedMealKind.EatingOut => command.RecipeId is null
                && command.LeftoversOf is null
                && !sourceScaleGiven,
            _ => command.RecipeId is null && command.LeftoversOf is not null,
        };

    private static IError ToLeftoversError(LeftoversProblem problem, bool sourceMoved) =>
        problem switch
        {
            LeftoversProblem.SourceMissing => new NoSuchPlannedMeal(),
            LeftoversProblem.SourceNotRecipe => new LeftoversSourceInvalid(),
            _ => new LeftoversBeforeSource(sourceMoved),
        };

    private static Result<PlannedMeal> CreateMeal(
        ProposalPick pick,
        DateOnly monday,
        Dictionary<Guid, string> titles,
        IReadOnlyList<Eater> roster,
        IReadOnlyList<Guid> everyone
    )
    {
        if (!WeekPlanRules.IsInWeek(monday, pick.Day))
            return Result.Fail<PlannedMeal>(new PlannedPlaceInvalid(true));
        if (!titles.TryGetValue(pick.RecipeId, out var title))
            return Result.Fail<PlannedMeal>(new NoSuchRecipe());

        var scale = pick.Leftovers ? Kitchen.Rational.One : CookLogRules.ParseScale(pick.Scale);
        if (scale is null)
            return Result.Fail<PlannedMeal>(new PlannedMealScaleInvalid(CookLogRules.ScalePartMax));

        var note = WeekPlanRules.CleanNote(pick.Note);
        if (note is { Length: > WeekPlanRules.NoteMaxLength })
            return Result.Fail<PlannedMeal>(
                new PlannedMealNoteTooLong(WeekPlanRules.NoteMaxLength)
            );

        var eating = pick.EaterIds is null
            ? Result.Ok(everyone)
            : ResolveEaters(pick.EaterIds, roster);
        if (eating.IsFailed)
            return eating.ToResult<PlannedMeal>();

        return Result.Ok(
            new PlannedMeal(
                Guid.CreateVersion7(),
                pick.Day,
                0,
                pick.Leftovers ? PlannedMealKind.Leftovers : PlannedMealKind.Recipe,
                pick.Leftovers ? null : pick.RecipeId,
                pick.Leftovers ? null : title,
                scale.Value,
                eating.Value,
                note
            )
        );
    }

    /// <summary>Finds the latest meal of this recipe on or before <paramref name="day"/>.</summary>
    private static Result<Guid> FindLeftoversSource(WeekPlan plan, Guid recipeId, DateOnly day)
    {
        var of = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe && m.RecipeId == recipeId)
            .ToList();
        if (of.Count == 0)
            return Result.Fail<Guid>(new NoSuchPlannedMeal());
        var before = of.Where(m => m.Day <= day)
            .OrderBy(m => m.Day)
            .ThenBy(m => m.Position)
            .ToList();
        return before.Count == 0
            ? Result.Fail<Guid>(new LeftoversBeforeSource(false))
            : Result.Ok(before[^1].Id);
    }

    private static async Task<IReadOnlyList<Eater>> ReadRosterAsync(
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(householdId, cancellationToken) is { } household
            ? EaterRules.BuildRoster(
                household,
                await eaters.ListAsync(householdId, cancellationToken)
            )
            : [];

    /// <summary>The ids of those eating; none given means the whole household.</summary>
    private static Result<IReadOnlyList<Guid>> ResolveEaters(
        IReadOnlyList<Guid>? given,
        IReadOnlyList<Eater> roster
    )
    {
        if (given is null)
            return Result.Ok<IReadOnlyList<Guid>>([.. roster.Select(e => e.Id)]);
        if (given.Count == 0)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Empty)
            );
        if (given.Distinct().Count() != given.Count)
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Repeated)
            );
        if (given.Any(id => roster.All(e => e.Id != id)))
            return Result.Fail<IReadOnlyList<Guid>>(
                new PlannedMealEatersInvalid(PlannedMealEatersProblem.Unknown)
            );
        return Result.Ok<IReadOnlyList<Guid>>([
            .. roster.Where(e => given.Contains(e.Id)).Select(e => e.Id),
        ]);
    }

    private static async Task<WeekPlanView> BuildWeekPlanViewAsync(
        WeekPlan plan,
        Guid householdId,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookLogRepository cookLog,
        IFoodCatalogue foods,
        CancellationToken cancellationToken
    )
    {
        var recipeMeals = plan
            .Meals.Where(m => m.Kind == PlannedMealKind.Recipe)
            .Select(m => m.Id)
            .ToList();
        var answers =
            recipeMeals.Count > 0
                ? (
                    await cookLog.ListForPlannedMealsAsync(
                        householdId,
                        recipeMeals,
                        cancellationToken
                    )
                )
                    .Where(e => e.PlannedMealId is not null)
                    .GroupBy(e => e.PlannedMealId!.Value)
                    .ToDictionary(g => g.Key, g => g.First())
                : [];
        var listings = new Dictionary<Guid, RecipeListing>();
        if (plan.Meals.Any(m => m.RecipeId is not null))
        {
            var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
                p.RecipeId
            );
            foreach (
                var listing in await recipes.ListAsync(
                    householdId,
                    cancellationToken: cancellationToken
                )
            )
                listings[listing.Id] = listing with
                {
                    Photo = photoOf.GetValueOrDefault(listing.Id),
                };
        }
        var roster = await ReadRosterAsync(householdId, households, eaters, cancellationToken);
        var recipeIds = plan.Meals.Select(m => m.RecipeId).OfType<Guid>().Distinct().ToList();
        var foodsByRecipe = await RecipeFoodsToCheck.ReadAsync(
            householdId,
            roster,
            recipeIds,
            recipes,
            foods,
            cancellationToken
        );
        return WeekPlanRules.BuildView(plan, roster, listings, answers, foodsByRecipe);
    }
}
