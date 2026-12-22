using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Domain.Calendar;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Calendar;

[WolverineHandler]
public static class CalendarHandlers
{
    private static readonly Dictionary<Guid, CookLogEntry> NoAnswers = [];
    private static readonly Dictionary<Guid, IReadOnlyList<LineFood>> NoFoods = [];

    public static async Task<Result<CalendarFeed?>> Handle(
        GetCalendarFeedStatus query,
        ICalendarFeedRepository feeds,
        CancellationToken cancellationToken
    ) =>
        Result.Ok<CalendarFeed?>(
            await feeds.FindAsync(query.Caller.HouseholdId, cancellationToken)
        );

    public static async Task<Result<IssuedCalendarFeed>> Handle(
        TurnOnCalendarFeed command,
        ICalendarFeedRepository feeds,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var issued = CalendarFeedRules.Issue(command.Caller.HouseholdId, clock.GetUtcNow());
        return await feeds.TurnOnAsync(
            command.Caller.HouseholdId,
            CalendarFeedRules.HashSecret(issued.Secret)!,
            issued.Feed.TurnedOnAt,
            cancellationToken
        )
            ? Result.Ok(issued)
            : Result.Fail<IssuedCalendarFeed>(new CalendarFeedAlreadyOn());
    }

    public static async Task<Result<IssuedCalendarFeed>> Handle(
        ReplaceCalendarFeed command,
        ICalendarFeedRepository feeds,
        CancellationToken cancellationToken
    )
    {
        var secret = CalendarFeedRules.GenerateSecret();
        return
            await feeds.ReplaceSecretAsync(
                command.Caller.HouseholdId,
                CalendarFeedRules.HashSecret(secret)!,
                cancellationToken
            )
                is { } feed
            ? Result.Ok(new IssuedCalendarFeed(feed, secret))
            : Result.Fail<IssuedCalendarFeed>(new CalendarFeedOff());
    }

    public static async Task<Result> Handle(
        TurnOffCalendarFeed command,
        ICalendarFeedRepository feeds,
        CancellationToken cancellationToken
    )
    {
        await feeds.TurnOffAsync(command.Caller.HouseholdId, cancellationToken);
        return Result.Ok();
    }

    public static async Task<Result<string>> Handle(
        ReadCalendarFeed query,
        ICalendarFeedRepository feeds,
        IWeekPlanRepository plans,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IRecipeRepository recipes,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (
            CalendarFeedRules.HashSecret(query.Secret) is not { } hash
            || await feeds.FindHouseholdAsync(hash, cancellationToken) is not { } householdId
            || await households.FindAsync(householdId, cancellationToken) is not { } household
        )
            return Result.Fail<string>(new NoSuchCalendarFeed());

        var now = clock.GetUtcNow();
        var window = CalendarFeedRules.GetWindow(DateOnly.FromDateTime(now.UtcDateTime));
        var roster = EaterRules.BuildRoster(
            household,
            await eaters.ListAsync(householdId, cancellationToken)
        );
        var weeks = (
            await plans.ListAsync(
                householdId,
                window.FirstMonday,
                window.LastMonday,
                cancellationToken
            )
        ).ToList();
        var listings = weeks.Any(plan => plan.Meals.Any(m => m.RecipeId is not null))
            ? (
                await recipes.ListAsync(householdId, cancellationToken: cancellationToken)
            ).ToDictionary(r => r.Id)
            : [];
        var views = weeks.SelectMany(plan =>
            WeekPlanRules.BuildView(plan, roster, listings, NoAnswers, NoFoods).Meals
        );

        return Result.Ok(CalendarFeedWriter.Write(now, [.. views], roster));
    }
}
