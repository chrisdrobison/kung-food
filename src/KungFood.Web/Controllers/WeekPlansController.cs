using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Planning;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's week plans: the meals planned by hand on the days of a week, which starts on a Monday.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class WeekPlansController(IMessageBus bus) : ControllerBase
{
    private const string Week = "week-plans/{monday}";

    /// <summary>Reads a week's plan.</summary>
    /// <remarks>A week nobody planned reads as an empty one; its plan is made by the first meal added.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <response code="200">The week's meals by day, then position, with the household's eaters.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), or cannot be read as a date.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Week, Name = "GetWeekPlan")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Get(
        Guid householdId,
        DateOnly monday,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                new GetWeekPlan(HttpContext.GetCaller(), monday),
                cancellationToken
            )
        );

    /// <summary>Puts a meal at the end of a day.</summary>
    /// <remarks>
    /// A recipe meal keeps the recipe's title as it is now, so the meal can still be named if the recipe is deleted. Eaters left out
    /// means everyone in the household now. A day holds at most 12 meals. A leftovers meal has no recipe and may name the recipe
    /// meal of the same week it is of in `leftoversOf`; `sourceScale`, when given with it, sets that meal's scale in the same change. A
    /// custom meal is something else the member names in `title`.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The day, the kind, and for a recipe its id and scale, for a custom meal its title; who eats; a note.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), the day is not in it (`planned-place-invalid`), the kind, recipe, `leftoversOf`, `sourceScale` and `title` do not go together (`planned-meal-kind-invalid`), the title of a custom meal is missing or too long (`planned-meal-title-invalid`), the scale or `sourceScale` is not above 0 (`planned-meal-scale-invalid`), the note is too long (`planned-meal-note-too-long`), the eaters are not valid (`planned-meal-eaters-invalid`), or the meal the leftovers are of is not a recipe meal (`leftovers-source-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or no such meal to be the leftovers' source in that week (`no-such-planned-meal`).</response>
    /// <response code="409">The day already holds 12 meals (`plan-day-full`), or the leftovers would not come after their meal (`leftovers-before-source`).</response>
    [HttpPost($"{Week}/meals", Name = "AddPlannedMeal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Add(
        Guid householdId,
        DateOnly monday,
        NewPlannedMeal request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                request.ToCommand(HttpContext.GetCaller(), monday),
                cancellationToken
            )
        );

    /// <summary>Changes a planned meal's scale, eaters and note.</summary>
    /// <remarks>All three replace what is there; leaving one out means 1, everyone, and no note. The scale of a meal that is not a recipe meal stays 1.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="mealId">The planned meal's id.</param>
    /// <param name="request">The new scale, eaters and note.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), the scale is not above 0 (`planned-meal-scale-invalid`), the note is too long (`planned-meal-note-too-long`) or the eaters are not valid (`planned-meal-eaters-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such meal in that week of its plan (`no-such-planned-meal`).</response>
    [HttpPut($"{Week}/meals/{{mealId:guid}}", Name = "ChangePlannedMeal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Change(
        Guid householdId,
        DateOnly monday,
        Guid mealId,
        PlannedMealChanges request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                request.ToCommand(HttpContext.GetCaller(), monday, mealId),
                cancellationToken
            )
        );

    /// <summary>Moves a planned meal to a day and a place in it.</summary>
    /// <remarks>
    /// The position counts the day without the meal, so the same call reorders a day and moves between days. Positions stay without gaps in both days.
    /// Leftovers must stay after the meal they are of, and a meal cannot move after its leftovers.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="mealId">The planned meal's id.</param>
    /// <param name="request">The day and the position.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), or the day is not in the week or the position is below 0 (`planned-place-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such meal in that week of its plan (`no-such-planned-meal`).</response>
    /// <response code="409">The day it moves to already holds 12 meals (`plan-day-full`), or the move would put leftovers before their meal (`leftovers-before-source`, `reason` says which was moved).</response>
    [HttpPut($"{Week}/meals/{{mealId:guid}}/place", Name = "PlacePlannedMeal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Place(
        Guid householdId,
        DateOnly monday,
        Guid mealId,
        PlannedMealPlace request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                new MovePlannedMeal(
                    HttpContext.GetCaller(),
                    monday,
                    mealId,
                    request.Day,
                    request.Position
                ),
                cancellationToken
            )
        );

    /// <summary>Takes a planned meal off the plan.</summary>
    /// <remarks>The leftovers of a meal go with it, in the same change.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="mealId">The planned meal's id.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such meal in that week of its plan (`no-such-planned-meal`).</response>
    [HttpDelete($"{Week}/meals/{{mealId:guid}}", Name = "RemovePlannedMeal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Remove(
        Guid householdId,
        DateOnly monday,
        Guid mealId,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                new RemovePlannedMeal(HttpContext.GetCaller(), monday, mealId),
                cancellationToken
            )
        );

    /// <summary>Says a planned recipe meal was not cooked, or takes that back.</summary>
    /// <remarks>
    /// The client passes its own date as `today`, because the server does not know what day it is where the household lives.
    /// A meal can be skipped on its day or after it. A meal with a cook log entry cannot be skipped. Skipping a skipped meal, or
    /// taking back a skip that is not there, changes nothing.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="mealId">The planned meal's id.</param>
    /// <param name="request">Whether it was not cooked, and the caller's date.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such meal in that week of its plan (`no-such-planned-meal`).</response>
    /// <response code="409">The meal is not a recipe meal (`planned-meal-not-a-recipe-meal`), its day is after `today` (`planned-meal-in-the-future`), or it already has a cook log entry (`planned-meal-already-recorded`).</response>
    [HttpPut($"{Week}/meals/{{mealId:guid}}/skipped", Name = "SkipPlannedMeal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> Skip(
        Guid householdId,
        DateOnly monday,
        Guid mealId,
        PlannedMealSkip request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                new SetPlannedMealSkipped(
                    HttpContext.GetCaller(),
                    monday,
                    mealId,
                    request.Skipped,
                    request.Today
                ),
                cancellationToken
            )
        );

    /// <summary>Puts the recipes of a week's meals on the shopping list.</summary>
    /// <remarks>
    /// One change to the list, so its version rises by one and the household's devices get one notice. A recipe planned more than once
    /// goes on at the exact sum of those meals' scales and replaces any earlier share of it. Meals that are not recipe meals and meals whose
    /// recipe was deleted are skipped. The week remembers when it was added. With `leaveOutPantry` the lines the pantry covers stay off the list (a food that is have or low in some location, and a staple it does not list as out; no substitute counts, no amount is compared) and `leftOut` names the foods on hand among them; the pantry is read only then, and a pantry with nothing on hand leaves nothing out.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The ids of the planned meals to add, and whether to leave out what the pantry has.</param>
    /// <response code="200">How many recipes went on, which replaced an earlier share, the list's new version, the week and the foods left out.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), or no named meal is a recipe meal with a recipe (`no-recipe-meals-to-shop`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or a named meal is not in that week of its plan (`no-such-planned-meal`).</response>
    [HttpPost($"{Week}/shopping-list", Name = "AddWeekToShoppingList")]
    [ProducesResponseType<WeekAddedToShoppingListDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<WeekAddedToShoppingListDetail>> AddToShoppingList(
        Guid householdId,
        DateOnly monday,
        AddWeekToShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<WeekAddedToShoppingList>>(
            new AddWeekToShoppingList(
                HttpContext.GetCaller(),
                monday,
                request.MealIds,
                request.LeaveOutPantry,
                request.LeftOut
            ),
            cancellationToken
        );
        return added.IsSuccess ? Ok(added.Value.ToDetail()) : ToRefusal(added.Errors[0]);
    }

    /// <summary>Reads the shopping list as it would be with meals of a week on it.</summary>
    /// <remarks>
    /// The named meals go on by the same rules as adding them, then the held recipe at 1 times, which replaces an earlier share of that
    /// recipe. It changes nothing: no version step, no notice and no mark on the week.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The meals, whether to leave out what the pantry covers, and a held recipe.</param>
    /// <response code="200">The list as it would be, what the meals and the recipe change, and what the meals need.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the week has no meal with one of the ids (`no-such-planned-meal`), or the held recipe is not in the household (`no-such-recipe`).</response>
    [HttpPost($"{Week}/shopping-list/preview", Name = "PreviewWeekOnShoppingList")]
    [ProducesResponseType<WeekShoppingPreviewDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<WeekShoppingPreviewDetail>> PreviewShoppingList(
        Guid householdId,
        DateOnly monday,
        WeekShoppingPreviewRequest request,
        CancellationToken cancellationToken
    )
    {
        var preview = await bus.InvokeAsync<Result<WeekShoppingPreview>>(
            new PreviewWeekOnShoppingList(
                HttpContext.GetCaller(),
                monday,
                request.MealIds,
                request.LeaveOutPantry,
                request.RecipeId
            ),
            cancellationToken
        );
        return preview.IsSuccess ? Ok(preview.Value.ToDetail()) : ToRefusal(preview.Errors[0]);
    }

    /// <summary>Proposes recipes for days of a week.</summary>
    /// <remarks>
    /// Chosen by code from the household's recipes, what each eater last said of them, when each was last cooked and what the week and
    /// the week before already hold; no model is asked. Each day gets one pick and up to two alternates, and a recipe appears once in an
    /// answer. A recipe already planned in the week is never proposed, nor one in `without`, nor on a day when someone eating that day is allergic to or avoids
    /// a food in it, when it takes longer than that day's time limit, or when someone eating that day refused it at both of their last two verdicts. `nights` say who eats and the
    /// limit for some days; the rest are for everyone with no limit. `locked` keeps picks of an earlier answer: they stay on their days, count for the week's variety and overlap, are never proposed for another day and have no alternates, and only
    /// the other days are chosen; a kept pick is checked against the rules of its night as it is now. `leftoversNights` gives that many days to leftovers: each is of the earliest pick one to three days before it that no other leftovers night is of, and that pick comes back at scale 2;
    /// fewer are given when too few days have such a pick. `preferences` are wishes for the week, at most 12, kept by points that outweigh the others, so they never break a night's rules: `nights` (between `min` and `max` meals of a `meal` kind: a tag, a protein group or meatless), `day` (that day's pick is of the kind), `use-food` (recipes with a catalogue food are preferred) and `avoid-food` (a recipe with the food is never proposed or offered as an alternate). Each comes back in `preferences` in the order asked, with whether the week meets it. `pantryFirst` (`off`, `some` or `most`; `off` when left out) prefers recipes with less to buy given the household's pantry: a food counts as on hand when it is have or low in some location, spices, oils, baking staples and water are never to buy, and the setting only moves picks by a few points, so it never removes a recipe, breaks a night's rules or outweighs a wish; a pick says so when the pantry has its main foods. Except when `off`, a food of the pantry dated from today to the week's Sunday is to be used up: the first meal that uses it on or before its date earns week points (6 for `some`, 20 for `most`, for at most 3 foods a meal), still never above a wish, and says "Uses the chicken thigh by Thursday"; a food counts as on hand on a night only up to its last date. The same facts always give the same answer.
    /// It changes nothing. The client passes its own date as `today`.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The days to fill, the caller's date, and recipes to leave out.</param>
    /// <response code="200">The days in date order, each with a pick and alternates and the reasons for each; a day no recipe is left for has none.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), no day is named, a day is named twice, is not in the week or is before `today`, or a night is named twice or for a day not asked for (`proposal-days-invalid`), `without` names more than 100 recipes (`proposal-without-too-long`), a time limit is not 5 to 600 minutes (`proposal-budget-invalid`), or a night's eaters are none, unknown or repeated (`planned-meal-eaters-invalid`), the leftovers nights are fewer than none or leave no night to cook on (`proposal-leftovers-invalid`), a kept pick is for a day not asked for or a day named twice (`proposal-days-invalid`), or kept picks repeat a recipe or keep one the week already holds (`proposal-picks-invalid`), or a preference is not valid (`proposal-preference-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or a kept recipe is not in it (`no-such-recipe`).</response>
    /// <response code="409">A kept pick breaks a rule of its night (`locked-pick-breaks-night-rules`, naming each).</response>
    [HttpPost($"{Week}/proposal", Name = "ProposeWeek")]
    [ProducesResponseType<WeekProposalDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<WeekProposalDetail>> Propose(
        Guid householdId,
        DateOnly monday,
        WeekProposalRequest request,
        CancellationToken cancellationToken
    )
    {
        var proposed = await bus.InvokeAsync<Result<WeekProposal>>(
            new ProposeWeek(
                HttpContext.GetCaller(),
                monday,
                request.Days,
                request.Today,
                request.Without ?? [],
                request.Nights is null
                    ? null
                    :
                    [
                        .. request.Nights.Select(n => new ProposalNightInput(
                            n.Day,
                            n.EaterIds,
                            n.BudgetMinutes
                        )),
                    ],
                request.Locked is null
                    ? null
                    : [.. request.Locked.Select(l => new LockedPick(l.Day, l.RecipeId))],
                request.LeftoversNights ?? 0,
                request.Preferences is null
                    ? null
                    : [.. request.Preferences.Select(p => p.ToPreference())],
                request.PantryFirst.ToPantryFirst()
            ),
            cancellationToken
        );
        return proposed.IsSuccess ? Ok(proposed.Value.ToDetail()) : ToRefusal(proposed.Errors[0]);
    }

    /// <summary>Reads a member's wishes for a week, written in their own words, into preferences to accept.</summary>
    /// <remarks>
    /// A model reads the text; it changes nothing and keeps nothing, and no preference applies until the member sends it with a proposal request.
    /// The answer gives, in the shape a proposal request takes, the `preferences` that were understood (a tag is the household's spelling, a food is a catalogue food), the time limits for nights, the parts of the text that could not be placed
    /// in the member's own words, and the wishes that disagree. An allergy, a person, a cost or anything else outside those kinds is never turned into a preference: it comes back in `notUnderstood`. At most 12 preferences; a tag the household has no recipe with, a food the catalogue does not know or a day not in `days` is left out and its words come back.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The days a proposal will be asked for, and the text.</param>
    /// <response code="200">What the text came to.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), no day is named, a day is named twice or is not in the week (`proposal-days-invalid`), or the text is blank or over 500 characters (`wish-text-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost($"{Week}/wishes", Name = "ReadWeekWishes")]
    [ProducesResponseType<WeekWishesDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult<WeekWishesDetail>> ReadWishes(
        Guid householdId,
        DateOnly monday,
        WeekWishesRequest request,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<WeekWishes>>(
            new ReadWeekWishes(HttpContext.GetCaller(), monday, request.Days, request.Text),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read.Errors[0]);
    }

    /// <summary>Adds the recipes of a proposal to a week.</summary>
    /// <remarks>
    /// Each pick becomes a recipe meal at the end of its day, at its `scale` (1 when it names none), for the eaters it names or everyone in the household, with no note, all in one change:
    /// if one cannot be added none is. A pick with `leftovers` becomes a leftovers meal of the recipe meal of that recipe on that day or the latest day before, in the week or added by this request, and is checked for its own eaters against that recipe.
    /// The picks need not have come from a proposal, and a recipe already planned that week may be added again.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="monday">The week's Monday, <c>yyyy-MM-dd</c>.</param>
    /// <param name="request">The days and recipes to add, one to 100, each recipe once.</param>
    /// <response code="200">The week as it is now.</response>
    /// <response code="400">The week is not a Monday (`week-invalid`), a day is not in it (`planned-place-invalid`), or there is no pick, more than 100, or a recipe twice as a meal (`proposal-picks-invalid`), or a pick's eaters are none, unknown or repeated (`planned-meal-eaters-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it (`no-such-recipe`), or leftovers of a recipe the week does not hold (`no-such-planned-meal`).</response>
    /// <response code="409">A day would hold more than 12 meals (`plan-day-full`), or the eaters of a pick's meal include someone allergic to a food in its recipe (`plan-has-allergy-conflict`, naming every such pick, leftovers included), or leftovers would come before their meal (`leftovers-before-source`).</response>
    [HttpPost($"{Week}/proposal/accepted", Name = "AcceptWeekProposal")]
    [ProducesResponseType<WeekPlanDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<WeekPlanDetail>> AcceptProposal(
        Guid householdId,
        DateOnly monday,
        AcceptWeekProposalRequest request,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await bus.InvokeAsync<Result<WeekPlanView>>(
                new AcceptWeekProposal(
                    HttpContext.GetCaller(),
                    monday,
                    [
                        .. request.Picks.Select(p => new ProposalPick(
                            p.Day,
                            p.RecipeId,
                            p.Scale?.ToString(),
                            p.EaterIds,
                            null,
                            p.Leftovers
                        )),
                    ]
                ),
                cancellationToken
            )
        );

    /// <summary>Says when a recipe is next planned.</summary>
    /// <remarks>
    /// The client passes its own date as `from`, because the server does not know what day it is where the household lives.
    /// A recipe planned on `from` itself counts. A recipe that was never planned, or only before `from`, has no date.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="from">The earliest day to look at, <c>yyyy-MM-dd</c>.</param>
    /// <response code="200">The first planned day, or none.</response>
    /// <response code="400">`from` cannot be read as a date.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("recipes/{recipeId:guid}/planned", Name = "GetRecipePlanned")]
    [ProducesResponseType<NextPlannedDayDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<NextPlannedDayDetail>> GetPlanned(
        Guid householdId,
        Guid recipeId,
        [FromQuery] DateOnly from,
        CancellationToken cancellationToken
    )
    {
        var next = await bus.InvokeAsync<Result<DateOnly?>>(
            new GetNextPlannedDay(HttpContext.GetCaller(), recipeId, from),
            cancellationToken
        );
        return next.IsSuccess
            ? Ok(new NextPlannedDayDetail(next.Value))
            : ToRefusal(next.Errors[0]);
    }

    private ActionResult<WeekPlanDetail> ToResponse(Result<WeekPlanView> result) =>
        result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result.Errors[0]);

    private ObjectResult RefuseLockedPicks(LockedPicksRefused refusal)
    {
        var problem = Problems.LockedPickBreaksNightRules.CreateProblemDetails(
            "Nothing was proposed: "
                + string.Join(
                    "; ",
                    refusal.Meals.Select(m =>
                        $"{m.Title} on {m.Meal.Day:yyyy-MM-dd} ("
                        + string.Join(
                            ", ",
                            m.Faults.Select(f => Mcp.PlanCheckReply.Describe(f.Fault))
                        )
                        + ")"
                    )
                )
                + ". Ask again without the kept pick."
        );
        problem.Extensions["meals"] = refusal
            .Meals.Select(m => new
            {
                Day = m.Meal.Day,
                m.Meal.RecipeId,
                m.Title,
                Faults = m.Faults.Select(f => new
                {
                    Kind = f.Fault.Kind switch
                    {
                        NightFaultKind.Allergy => "allergy",
                        NightFaultKind.Avoided => "avoided",
                        NightFaultKind.OverTime => "over-time",
                        _ => "refused-twice",
                    },
                    f.Fault.EaterId,
                    f.Fault.EaterName,
                    Food = f.Fault.FoodName,
                    f.Fault.Minutes,
                    LimitMinutes = f.Fault.BudgetMinutes,
                }),
            })
            .ToList();
        return StatusCode(Problems.LockedPickBreaksNightRules.Status, problem);
    }

    private ObjectResult RefuseAllergyConflict(IReadOnlyList<ProposalPickRefusal> refusals)
    {
        var problem = Problems.PlanHasAllergyConflict.CreateProblemDetails(
            "Some meals have a food someone eating them is allergic to, so none was added."
        );
        problem.Extensions["meals"] = refusals
            .Select(r => ((PickHasAllergyConflict)r.Error).Meal)
            .Select(m => new
            {
                m.Index,
                Day = m.Meal.Day,
                m.Meal.RecipeId,
                m.Title,
                Conflicts = m
                    .Faults.Where(f => f.Blocking)
                    .Select(f => new
                    {
                        f.Fault.EaterId,
                        f.Fault.EaterName,
                        Food = f.Fault.FoodName,
                    }),
            })
            .ToList();
        return StatusCode(Problems.PlanHasAllergyConflict.Status, problem);
    }

    private ActionResult ToRefusal(IError error)
    {
        switch (error)
        {
            case WeekInvalid refusal:
                var week = Problems.WeekInvalid.CreateProblemDetails(
                    refusal.Problem == WeekProblem.NotMonday
                        ? "A week is named by its Monday."
                        : "The week is outside the dates kept."
                );
                week.Extensions["reason"] =
                    refusal.Problem == WeekProblem.NotMonday ? "not-monday" : "out-of-range";
                return StatusCode(Problems.WeekInvalid.Status, week);
            case PlannedPlaceInvalid refusal:
                var place = Problems.PlannedPlaceInvalid.CreateProblemDetails(
                    refusal.DayOutsideWeek
                        ? "The day must be one of the seven days of the week."
                        : "The position must be 0 or more."
                );
                place.Extensions["reason"] = refusal.DayOutsideWeek
                    ? "day-outside-week"
                    : "position-below-zero";
                return StatusCode(Problems.PlannedPlaceInvalid.Status, place);
            case PlannedMealKindInvalid:
                return StatusCode(
                    Problems.PlannedMealKindInvalid.Status,
                    Problems.PlannedMealKindInvalid.CreateProblemDetails(
                        "The kind of meal does not go with what was sent for it."
                    )
                );
            case PlannedMealScaleInvalid refusal:
                return StatusCode(
                    Problems.PlannedMealScaleInvalid.Status,
                    Problems.PlannedMealScaleInvalid.CreateProblemDetails(
                        $"The scale must be above 0, with a numerator and a denominator of at most {refusal.Limit}."
                    )
                );
            case PlannedMealNoteTooLong refusal:
                return StatusCode(
                    Problems.PlannedMealNoteTooLong.Status,
                    Problems.PlannedMealNoteTooLong.CreateProblemDetails(
                        $"A note is at most {refusal.Limit} characters."
                    )
                );
            case PlannedMealTitleInvalid refusal:
                return StatusCode(
                    Problems.PlannedMealTitleInvalid.Status,
                    Problems.PlannedMealTitleInvalid.CreateProblemDetails(
                        $"A title of 1 to {refusal.Limit} characters is needed."
                    )
                );
            case PlannedMealEatersInvalid refusal:
                var eaters = Problems.PlannedMealEatersInvalid.CreateProblemDetails(
                    refusal.Problem switch
                    {
                        PlannedMealEatersProblem.Empty => "At least one eater must be eating.",
                        PlannedMealEatersProblem.Unknown => "An eater is not in this household.",
                        _ => "An eater is named twice.",
                    }
                );
                eaters.Extensions["reason"] = refusal.Problem switch
                {
                    PlannedMealEatersProblem.Empty => "empty",
                    PlannedMealEatersProblem.Unknown => "unknown",
                    _ => "repeated",
                };
                return StatusCode(Problems.PlannedMealEatersInvalid.Status, eaters);
            case PlanDayFull refusal:
                return StatusCode(
                    Problems.PlanDayFull.Status,
                    Problems.PlanDayFull.CreateProblemDetails(
                        $"A day holds at most {refusal.Limit} meals."
                    )
                );
            case LeftoversSourceInvalid:
                return StatusCode(
                    Problems.LeftoversSourceInvalid.Status,
                    Problems.LeftoversSourceInvalid.CreateProblemDetails(
                        "Leftovers can only be of a recipe meal."
                    )
                );
            case LeftoversBeforeSource refusal:
                var order = Problems.LeftoversBeforeSource.CreateProblemDetails(
                    refusal.SourceMoved
                        ? "A meal cannot come after its leftovers: move the leftovers later first."
                        : "Leftovers must come on a later day than the meal they are of, or later on the same day."
                );
                order.Extensions["reason"] = refusal.SourceMoved
                    ? "source-after-leftovers"
                    : "leftovers-before-source";
                return StatusCode(Problems.LeftoversBeforeSource.Status, order);
            case ProposalPicksRefused refusal:
                return refusal.Refusals.All(r => r.Error is PickHasAllergyConflict)
                    ? RefuseAllergyConflict(refusal.Refusals)
                    : ToRefusal(
                        refusal.Refusals.First(r => r.Error is not PickHasAllergyConflict).Error
                    );
            case NoSuchPlannedMeal:
                return StatusCode(
                    Problems.NoSuchPlannedMeal.Status,
                    Problems.NoSuchPlannedMeal.CreateProblemDetails(
                        "There is no meal with that id planned in that week of this household."
                    )
                );
            case PlannedMealNotRecipeMeal:
                return StatusCode(
                    Problems.PlannedMealNotRecipeMeal.Status,
                    Problems.PlannedMealNotRecipeMeal.CreateProblemDetails(
                        "Only a recipe meal can be skipped."
                    )
                );
            case PlannedMealInTheFuture:
                return StatusCode(
                    Problems.PlannedMealInTheFuture.Status,
                    Problems.PlannedMealInTheFuture.CreateProblemDetails(
                        "A meal can be skipped on its day or after it, not before."
                    )
                );
            case PlannedMealAlreadyRecorded:
                return StatusCode(
                    Problems.PlannedMealAlreadyRecorded.Status,
                    Problems.PlannedMealAlreadyRecorded.CreateProblemDetails(
                        "The meal already has a cook log entry, so it cannot also be skipped."
                    )
                );
            case NoRecipeMealsToShop:
                return StatusCode(
                    Problems.NoRecipeMealsToShop.Status,
                    Problems.NoRecipeMealsToShop.CreateProblemDetails(
                        "Name at least one recipe meal of the week whose recipe still exists."
                    )
                );
            case ProposalDaysInvalid:
                return StatusCode(
                    Problems.ProposalDaysInvalid.Status,
                    Problems.ProposalDaysInvalid.CreateProblemDetails(
                        "Name at least one day, each once, from today on and within the week."
                    )
                );
            case ProposalWithoutTooLong refusal:
                return StatusCode(
                    Problems.ProposalWithoutTooLong.Status,
                    Problems.ProposalWithoutTooLong.CreateProblemDetails(
                        $"At most {refusal.Limit} recipes can be left out."
                    )
                );
            case ProposalPreferenceInvalid refusal:
                return StatusCode(
                    Problems.ProposalPreferenceInvalid.Status,
                    Problems.ProposalPreferenceInvalid.CreateProblemDetails(
                        refusal.Problem switch
                        {
                            PreferenceProblem.TooMany =>
                                $"At most {WeekPreferenceRules.Max} preferences can be given.",
                            PreferenceProblem.Shape =>
                                "A preference gives the fields its kind uses and no others.",
                            PreferenceProblem.Counts =>
                                $"A nights preference has 0 to {WeekPreferenceRules.MaxNights} meals, and a maximum of at least its minimum.",
                            PreferenceProblem.DayNotProposed =>
                                "A day preference names a day being proposed for.",
                            PreferenceProblem.DayKept =>
                                "A day with a kept pick cannot have a preference.",
                            PreferenceProblem.UnknownTag =>
                                "The household has no recipe with that tag.",
                            _ => "That food is not in the catalogue.",
                        }
                    )
                );
            case ProposalLeftoversInvalid refusal:
                return StatusCode(
                    Problems.ProposalLeftoversInvalid.Status,
                    Problems.ProposalLeftoversInvalid.CreateProblemDetails(
                        refusal.Max == 0
                            ? "These days leave no night to give to leftovers."
                            : $"Ask for 0 to {refusal.Max} leftovers nights, leaving a night to cook on."
                    )
                );
            case LockedPicksRefused refusal:
                return RefuseLockedPicks(refusal);
            case ProposalBudgetInvalid refusal:
                return StatusCode(
                    Problems.ProposalBudgetInvalid.Status,
                    Problems.ProposalBudgetInvalid.CreateProblemDetails(
                        $"A time limit is {refusal.Min} to {refusal.Max} minutes."
                    )
                );
            case ProposalPicksInvalid refusal:
                var picks = Problems.ProposalPicksInvalid.CreateProblemDetails(
                    refusal.Problem switch
                    {
                        ProposalPicksProblem.Empty => "Name at least one recipe to add.",
                        ProposalPicksProblem.TooMany =>
                            $"At most {WeekProposer.MaxPicks} recipes can be added at once.",
                        _ => "A recipe can be added once in one change.",
                    }
                );
                picks.Extensions["reason"] = refusal.Problem switch
                {
                    ProposalPicksProblem.Empty => "empty",
                    ProposalPicksProblem.TooMany => "too-many",
                    _ => "recipe-repeated",
                };
                return StatusCode(Problems.ProposalPicksInvalid.Status, picks);
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.CreateProblemDetails(
                        "There is no recipe with that id in this household."
                    )
                );
            case WishTextInvalid refusal:
                return StatusCode(
                    Problems.WishTextInvalid.Status,
                    Problems.WishTextInvalid.CreateProblemDetails(
                        $"Write 1 to {refusal.Limit} characters about the week."
                    )
                );
            default:
                return ModelRefusals.ToProblem(error) is { Status: { } status } model
                    ? StatusCode(status, model)
                    : StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
