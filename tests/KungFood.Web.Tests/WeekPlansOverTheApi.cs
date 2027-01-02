using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Models;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Images;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The week plan endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the plan does
/// is tested in KungFood.Specs/Rules/Planning and on Postgres in KungFood.Integration.Tests/Planning.
/// </summary>
public class WeekPlansOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid MealId = Guid.NewGuid();
    private static readonly Guid EntryId = Guid.NewGuid();
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateOnly Tuesday = new(2026, 12, 15);
    private static readonly string Root =
        $"/api/households/{Household}/week-plans/{Monday:yyyy-MM-dd}";

    private static readonly IReadOnlyList<Eater> Eaters =
    [
        new(Sam, "Sam", Sam, []),
        new(Robin, "Robin", null, []),
    ];

    private static PlannedMealView CreateRecipeMealView(
        PlannedOutcome outcome = PlannedOutcome.None,
        CookLogEntry? entry = null
    ) =>
        new(
            new PlannedMeal(
                MealId,
                Tuesday,
                0,
                PlannedMealKind.Recipe,
                RecipeId,
                "Chili",
                new Rational(3, 2),
                [Sam, Robin],
                "Hot"
            ),
            "Chili",
            false,
            [Sam, Robin],
            true,
            [],
            RecipeId,
            Outcome: outcome,
            Entry: entry,
            Photo: new RecipePhoto(
                Guid.NewGuid(),
                RecipeId,
                new BlobId(Guid.NewGuid()),
                ImageFormat.Jpeg,
                400,
                300,
                RecipePhotoState.Processing,
                Sam,
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)
            ),
            ShownMinutes: 40
        );

    private static PlannedMealView CreateShoppedMealView()
    {
        var view = CreateRecipeMealView();
        return view with { Meal = view.Meal with { ShoppedScale = view.Meal.Scale } };
    }

    private static WeekPlanView CreateWeekView(params PlannedMealView[] meals) =>
        new(Monday, Eaters, meals, null);

    [Test]
    public async Task Reading_a_week_is_a_200_of_the_week_with_its_eaters_and_meals_by_day_and_place()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var entry = new CookLogEntry(
            EntryId,
            RecipeId,
            Tuesday,
            Rational.One,
            null,
            Sam,
            new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero),
            [new EaterVerdict(Robin, "Robin", Verdict.Loved, null)]
        );
        site.Bus.WhenInvokedMessageOf<GetWeekPlan>(q =>
                q.Caller.HouseholdId == Household && q.Monday == Monday
            )
            .RespondWith(
                Result.Ok(CreateWeekView(CreateRecipeMealView(PlannedOutcome.Cooked, entry)))
            );

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var week = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(week.GetProperty("week").GetString()).IsEqualTo("2026-12-14");
        await Assert
            .That(week.GetProperty("addedToShoppingAt").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(week.GetProperty("eaters").GetRawText())
            .IsEqualTo($$"""[{"id":"{{Sam}}","name":"Sam"},{"id":"{{Robin}}","name":"Robin"}]""");
        var meal = week.GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("id").GetGuid()).IsEqualTo(MealId);
        await Assert.That(meal.GetProperty("day").GetString()).IsEqualTo("2026-12-15");
        await Assert.That(meal.GetProperty("position").GetInt32()).IsEqualTo(0);
        await Assert.That(meal.GetProperty("kind").GetString()).IsEqualTo("Recipe");
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Chili");
        await Assert.That(meal.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(meal.GetProperty("recipeGone").GetBoolean()).IsFalse();
        await Assert
            .That(meal.GetProperty("scale").GetRawText())
            .IsEqualTo("""{"numerator":3,"denominator":2}""");
        await Assert
            .That(meal.GetProperty("eaterIds").GetRawText())
            .IsEqualTo($$"""["{{Sam}}","{{Robin}}"]""");
        await Assert.That(meal.GetProperty("everyone").GetBoolean()).IsTrue();
        await Assert.That(meal.GetProperty("note").GetString()).IsEqualTo("Hot");
        await Assert.That(meal.GetProperty("totalMinutes").GetInt32()).IsEqualTo(40);
        await Assert.That(meal.GetProperty("photo").GetProperty("width").GetInt32()).IsEqualTo(400);
        await Assert.That(meal.GetProperty("foodConflicts").GetRawText()).IsEqualTo("[]");
        var outcome = meal.GetProperty("outcome");
        await Assert.That(outcome.GetProperty("kind").GetString()).IsEqualTo("Cooked");
        await Assert.That(outcome.GetProperty("entryId").GetGuid()).IsEqualTo(EntryId);
        await Assert.That(outcome.GetProperty("cookedOn").GetString()).IsEqualTo("2026-12-15");
        await Assert
            .That(outcome.GetProperty("verdicts")[0].GetProperty("verdict").GetString())
            .IsEqualTo("Loved");
    }

    [Test]
    public async Task A_skipped_meal_reads_with_a_skipped_outcome_and_one_with_none_has_none()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetWeekPlan>()
            .RespondWith(
                Result.Ok(
                    CreateWeekView(
                        CreateRecipeMealView(PlannedOutcome.Skipped),
                        CreateRecipeMealView() with
                        {
                            Meal = CreateRecipeMealView().Meal with { Id = Guid.NewGuid() },
                        }
                    )
                )
            );

        var week = await (
            await site.CreateClient(Sam).GetAsync(Root)
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(week.GetProperty("meals")[0].GetProperty("outcome").GetRawText())
            .IsEqualTo("""{"kind":"Skipped"}""");
        await Assert
            .That(week.GetProperty("meals")[1].GetProperty("outcome").GetRawText())
            .IsEqualTo("""{"kind":"None"}""");
    }

    [Test]
    public async Task A_leftovers_meal_and_an_eating_out_meal_read_with_their_kind_and_the_source_and_no_title_for_eating_out()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var leftovers = CreateRecipeMealView() with
        {
            Meal = CreateRecipeMealView().Meal with
            {
                Id = Guid.NewGuid(),
                Kind = PlannedMealKind.Leftovers,
                RecipeId = null,
                LeftoversOf = MealId,
            },
            SourceDay = Tuesday,
        };
        var eatingOut = new PlannedMealView(
            new PlannedMeal(
                Guid.NewGuid(),
                Tuesday,
                2,
                PlannedMealKind.EatingOut,
                null,
                null,
                Rational.One,
                [Sam],
                null
            ),
            null,
            false,
            [Sam],
            false,
            []
        );
        site.Bus.WhenInvokedMessageOf<GetWeekPlan>()
            .RespondWith(Result.Ok(CreateWeekView(leftovers, eatingOut)));

        var meals = (
            await (
                await site.CreateClient(Sam).GetAsync(Root)
            ).Content.ReadFromJsonAsync<JsonElement>()
        ).GetProperty("meals");

        await Assert.That(meals[0].GetProperty("kind").GetString()).IsEqualTo("Leftovers");
        await Assert.That(meals[0].GetProperty("leftoversOf").GetGuid()).IsEqualTo(MealId);
        await Assert.That(meals[0].GetProperty("sourceDay").GetString()).IsEqualTo("2026-12-15");
        await Assert.That(meals[1].GetProperty("kind").GetString()).IsEqualTo("EatingOut");
        await Assert.That(meals[1].TryGetProperty("title", out _)).IsFalse();
        await Assert.That(meals[1].TryGetProperty("recipeId", out _)).IsFalse();
        await Assert.That(meals[1].GetProperty("everyone").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Adding_a_meal_sends_the_day_kind_recipe_scale_eaters_note_and_leftovers_source_and_is_a_200_of_the_week()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddPlannedMeal>(c =>
                c.Caller.HouseholdId == Household
                && c.Monday == Monday
                && c.Day == Tuesday
                && c.Kind == PlannedMealKind.Leftovers
                && c.RecipeId == null
                && c.ScaleNumerator == 2
                && c.ScaleDenominator == 1
                && c.EaterIds!.SequenceEqual(new[] { Robin })
                && c.Note == " Hot "
                && c.LeftoversOf == MealId
                && c.SourceScaleNumerator == 3
                && c.SourceScaleDenominator == 2
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/meals",
                new
                {
                    day = "2026-12-15",
                    kind = "Leftovers",
                    scale = new { numerator = 2, denominator = 1 },
                    eaterIds = new[] { Robin },
                    note = " Hot ",
                    leftoversOf = MealId,
                    sourceScale = new { numerator = 3, denominator = 2 },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var week = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(week.GetProperty("meals").GetArrayLength()).IsEqualTo(1);
    }

    [Test]
    public async Task Adding_a_recipe_meal_sends_its_recipe_and_an_eating_out_meal_sends_none()
    {
        var recipeId = Guid.NewGuid();
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddPlannedMeal>(c =>
                c.Kind == PlannedMealKind.Recipe && c.RecipeId == recipeId
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));
        site.Bus.WhenInvokedMessageOf<AddPlannedMeal>(c =>
                c.Kind == PlannedMealKind.EatingOut && c.RecipeId == null
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var recipe = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/meals",
                new
                {
                    day = "2026-12-15",
                    kind = "Recipe",
                    recipeId,
                }
            );
        var eatingOut = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/meals", new { day = "2026-12-15", kind = "EatingOut" });

        await Assert.That(recipe.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(eatingOut.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_custom_meal_is_sent_with_its_title_and_reads_as_custom_with_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var view = CreateRecipeMealView();
        var custom = view with
        {
            Meal = view.Meal with
            {
                Kind = PlannedMealKind.Custom,
                RecipeId = null,
                CustomTitle = "Frozen pizza",
            },
            Title = "Frozen pizza",
            RecipeId = null,
        };
        site.Bus.WhenInvokedMessageOf<AddPlannedMeal>(c =>
                c.Kind == PlannedMealKind.Custom && c.Title == "Frozen pizza" && c.RecipeId == null
            )
            .RespondWith(Result.Ok(CreateWeekView(custom)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/meals",
                new
                {
                    day = "2026-12-15",
                    kind = "Custom",
                    title = "Frozen pizza",
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var meal = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("meals")[
            0
        ];
        await Assert.That(meal.GetProperty("kind").GetString()).IsEqualTo("Custom");
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Frozen pizza");
        await Assert.That(meal.TryGetProperty("recipeId", out _)).IsFalse();
    }

    [Test]
    public async Task Changing_a_meal_sends_the_scale_eaters_and_note()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdatePlannedMeal>(c =>
                c.MealId == MealId
                && c.Monday == Monday
                && c.ScaleNumerator == 3
                && c.ScaleDenominator == 2
                && c.EaterIds!.SequenceEqual(new[] { Robin })
                && c.Note == "Mild"
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/meals/{MealId}",
                new
                {
                    scale = new { numerator = 3, denominator = 2 },
                    eaterIds = new[] { Robin },
                    note = "Mild",
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Placing_a_meal_sends_the_day_and_position()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<MovePlannedMeal>(c =>
                c.MealId == MealId && c.Day == Tuesday && c.Position == 1
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/meals/{MealId}/place",
                new { day = "2026-12-15", position = 1 }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Removing_a_meal_is_a_200_of_the_week()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemovePlannedMeal>(c =>
                c.MealId == MealId && c.Monday == Monday
            )
            .RespondWith(Result.Ok(CreateWeekView()));

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/meals/{MealId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("meals")
                    .GetRawText()
            )
            .IsEqualTo("[]");
    }

    [Test]
    public async Task Skipping_a_meal_sends_whether_it_was_skipped_and_the_callers_date_and_is_a_200_of_the_week()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetPlannedMealSkipped>(c =>
                c.MealId == MealId
                && c.Monday == Monday
                && c.Skipped
                && c.Today == new DateOnly(2026, 12, 16)
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView(PlannedOutcome.Skipped))));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/meals/{MealId}/skipped",
                new { skipped = true, today = "2026-12-16" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var week = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(
                week.GetProperty("meals")[0].GetProperty("outcome").GetProperty("kind").GetString()
            )
            .IsEqualTo("Skipped");
    }

    [Test]
    public async Task Adding_a_week_to_the_shopping_list_sends_the_meal_ids_and_leaveOutPantry_and_is_a_200_of_what_went_on_the_week_and_the_foods_left_out()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var replaced = Guid.NewGuid();
        var line = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<AddWeekToShoppingList>(c =>
                c.Monday == Monday
                && c.MealIds!.SequenceEqual(new[] { MealId })
                && c.LeaveOutPantry
                && c.LeftOut!.SequenceEqual(new[] { line })
            )
            .RespondWith(
                Result.Ok(
                    new WeekAddedToShoppingList(
                        [
                            new WeekRecipeToShop(replaced, "Soup", Rational.One, [], []),
                            new WeekRecipeToShop(Guid.NewGuid(), "Bread", Rational.One, [], []),
                        ],
                        [replaced],
                        new ShoppingListView([], 7),
                        CreateWeekView(CreateShoppedMealView()) with
                        {
                            AddedToShoppingAt = new DateTimeOffset(
                                2026,
                                12,
                                14,
                                9,
                                30,
                                0,
                                TimeSpan.Zero
                            ),
                        },
                        [new LeftOutFood("Rice", true)]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/shopping-list",
                new
                {
                    mealIds = new[] { MealId },
                    leaveOutPantry = true,
                    leftOut = new[] { line },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var added = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(added.GetProperty("recipesAdded").GetInt32()).IsEqualTo(2);
        await Assert.That(added.GetProperty("replacedRecipeIds")[0].GetGuid()).IsEqualTo(replaced);
        await Assert.That(added.GetProperty("shoppingListVersion").GetInt64()).IsEqualTo(7);
        await Assert
            .That(added.GetProperty("week").GetProperty("meals").GetArrayLength())
            .IsEqualTo(1);
        await Assert
            .That(
                added
                    .GetProperty("week")
                    .GetProperty("meals")[0]
                    .GetProperty("shopped")
                    .GetBoolean()
            )
            .IsTrue();
        await Assert
            .That(added.GetProperty("week").GetProperty("addedToShoppingAt").ValueKind)
            .IsEqualTo(JsonValueKind.String);
        await Assert
            .That(added.GetProperty("leftOut")[0].GetProperty("name").GetString())
            .IsEqualTo("Rice");
        await Assert.That(added.GetProperty("leftOut")[0].GetProperty("low").GetBoolean()).IsTrue();
    }

    [Test]
    [Arguments("shopping-list")]
    [Arguments("shopping-list/preview")]
    public async Task Shopping_for_a_week_without_meal_ids_is_a_400_and_never_every_meal(
        string path
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var client = site.CreateClient(Sam);

        var missing = await client.PostAsJsonAsync($"{Root}/{path}", new { });
        var nothing = await client.PostAsJsonAsync(
            $"{Root}/{path}",
            new { mealIds = (Guid[]?)null }
        );

        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Previewing_a_week_on_the_shopping_list_sends_the_meals_and_the_held_recipe_and_is_a_200_of_the_list_and_what_to_buy()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var item = Guid.NewGuid();
        var other = Guid.NewGuid();
        var line = Guid.NewGuid();
        var amount = new ShoppingAmount([Quantity.Exact(new Rational(3, 2), Unit.Cup)], false);
        site.Bus.WhenInvokedMessageOf<PreviewWeekOnShoppingList>(q =>
                q.Caller.HouseholdId == Household
                && q.Monday == Monday
                && q.MealIds!.SequenceEqual(new[] { MealId })
                && q.LeaveOutPantry
                && q.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok(
                    new WeekShoppingPreview(
                        new ShoppingListView([], 7),
                        [item],
                        [other],
                        [
                            new ThingsToBuyAisle(
                                FoodAisle.Produce,
                                [new ThingToBuy("Leek", "leek", amount, [line])]
                            ),
                            new ThingsToBuyAisle(
                                null,
                                [new ThingToBuy("zorblax", null, amount, [])]
                            ),
                        ],
                        true,
                        [new LeftOutFood("Rice", true)],
                        [],
                        []
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/shopping-list/preview",
                new
                {
                    mealIds = new[] { MealId },
                    leaveOutPantry = true,
                    recipeId = RecipeId,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(preview.GetProperty("list").GetProperty("version").GetInt64())
            .IsEqualTo(7);
        await Assert.That(preview.GetProperty("changed")[0].GetGuid()).IsEqualTo(item);
        await Assert.That(preview.GetProperty("changedByRecipe")[0].GetGuid()).IsEqualTo(other);
        await Assert.That(preview.GetProperty("stocked").GetBoolean()).IsTrue();
        await Assert
            .That(preview.GetProperty("leftOut")[0].GetProperty("name").GetString())
            .IsEqualTo("Rice");
        var things = preview.GetProperty("things");
        await Assert.That(things[0].GetProperty("aisle").GetString()).IsEqualTo("Produce");
        var leek = things[0].GetProperty("things")[0];
        await Assert.That(leek.GetProperty("text").GetString()).IsEqualTo("Leek");
        await Assert.That(leek.GetProperty("foodId").GetString()).IsEqualTo("leek");
        await Assert.That(leek.GetProperty("lineIds")[0].GetGuid()).IsEqualTo(line);
        await Assert
            .That(
                leek.GetProperty("amount").GetProperty("parts")[0].GetProperty("unit").GetString()
            )
            .IsEqualTo("cup");
        await Assert.That(things[1].TryGetProperty("aisle", out _)).IsFalse();
        await Assert
            .That(things[1].GetProperty("things")[0].TryGetProperty("foodId", out _))
            .IsFalse();
    }

    [Test]
    public async Task Proposing_sends_the_days_today_and_what_to_leave_out_and_is_a_200_of_picks_alternates_and_the_count_left_out()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var other = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ProposeWeek>(c =>
                c.Monday == Monday
                && c.Days!.SequenceEqual(new[] { Tuesday })
                && c.Today == new DateOnly(2026, 12, 14)
                && c.Without.SequenceEqual(new[] { other })
                && c.Nights!.Count == 1
                && c.Nights[0].Day == Tuesday
                && c.Nights[0].EaterIds!.SequenceEqual(new[] { Robin })
                && c.Nights[0].BudgetMinutes == 30
            )
            .RespondWith(
                Result.Ok(
                    new WeekProposal(
                        [
                            new ProposedDay(
                                Tuesday,
                                new ProposedRecipe(RecipeId, "Chili", ["Never cooked"]),
                                [new ProposedRecipe(other, "Soup", [])],
                                [new ProposedEater(Robin, "Robin")],
                                30
                            ),
                            new ProposedDay(new DateOnly(2026, 12, 16), null, [], [], null),
                        ],
                        3
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal",
                new
                {
                    days = new[] { "2026-12-15" },
                    today = "2026-12-14",
                    without = new[] { other },
                    nights = new[]
                    {
                        new
                        {
                            day = "2026-12-15",
                            eaterIds = new[] { Robin },
                            budgetMinutes = 30,
                        },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var proposal = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(proposal.GetProperty("leftOut").GetInt32()).IsEqualTo(3);
        var first = proposal.GetProperty("days")[0];
        await Assert.That(first.GetProperty("day").GetString()).IsEqualTo("2026-12-15");
        await Assert
            .That(first.GetProperty("pick").GetRawText())
            .IsEqualTo(
                $$"""{"recipeId":"{{RecipeId}}","title":"Chili","reasons":["Never cooked"]}"""
            );
        await Assert.That(first.GetProperty("alternates").GetArrayLength()).IsEqualTo(1);
        await Assert
            .That(first.GetProperty("eaters")[0].GetProperty("id").GetGuid())
            .IsEqualTo(Robin);
        await Assert.That(first.GetProperty("budgetMinutes").GetInt32()).IsEqualTo(30);
        await Assert
            .That(proposal.GetProperty("days")[1].GetProperty("pick").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task Proposing_without_naming_without_sends_an_empty_list_and_no_nights()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposeWeek>(c => c.Without.Count == 0 && c.Nights is null)
            .RespondWith(Result.Ok(new WeekProposal([])));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal",
                new { days = new[] { "2026-12-15" }, today = "2026-12-14" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments(null, PantryFirst.Off)]
    [Arguments("off", PantryFirst.Off)]
    [Arguments("some", PantryFirst.Some)]
    [Arguments("most", PantryFirst.Most)]
    public async Task Proposing_sends_how_much_to_prefer_the_pantry_and_absent_means_off(
        string? sent,
        PantryFirst expected
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposeWeek>(c => c.PantryFirst == expected)
            .RespondWith(Result.Ok(new WeekProposal([])));
        var body = sent is null
            ? """{"days":["2026-12-15"],"today":"2026-12-14"}"""
            : $$"""{"days":["2026-12-15"],"today":"2026-12-14","pantryFirst":"{{sent}}"}""";

        var response = await site.CreateClient(Sam)
            .PostAsync(
                $"{Root}/proposal",
                new StringContent(body, Encoding.UTF8, "application/json")
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Proposing_with_a_pantry_setting_that_is_not_known_is_a_400_and_asks_nothing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsync(
                $"{Root}/proposal",
                new StringContent(
                    """{"days":["2026-12-15"],"today":"2026-12-14","pantryFirst":"lots"}""",
                    Encoding.UTF8,
                    "application/json"
                )
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                site.Bus.Invoked.OfType<Wolverine.Envelope>()
                    .Select(e => e.Message)
                    .OfType<ProposeWeek>()
            )
            .IsEmpty();
    }

    [Test]
    public async Task Proposing_sends_the_kept_picks_and_the_leftovers_nights_and_answers_what_was_kept_and_what_is_leftovers()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var kept = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ProposeWeek>(c =>
                c.Locked!.Count == 1
                && c.Locked[0] == new LockedPick(Tuesday, kept)
                && c.LeftoversNights == 1
            )
            .RespondWith(
                Result.Ok(
                    new WeekProposal([
                        new ProposedDay(
                            Tuesday,
                            new ProposedRecipe(kept, "Chili", []),
                            [],
                            [],
                            null,
                            true,
                            2
                        ),
                        new ProposedDay(
                            new DateOnly(2026, 12, 16),
                            null,
                            [],
                            [],
                            null,
                            Leftovers: new ProposedLeftovers(Tuesday, kept, "Chili")
                        ),
                    ])
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal",
                new
                {
                    days = new[] { "2026-12-15", "2026-12-16" },
                    today = "2026-12-14",
                    locked = new[] { new { day = "2026-12-15", recipeId = kept } },
                    leftoversNights = 1,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var days = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("days");
        await Assert.That(days[0].GetProperty("locked").GetBoolean()).IsTrue();
        await Assert.That(days[0].GetProperty("scale").GetInt32()).IsEqualTo(2);
        await Assert.That(days[0].GetProperty("leftovers").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(days[1].GetProperty("locked").GetBoolean()).IsFalse();
        await Assert.That(days[1].GetProperty("scale").GetInt32()).IsEqualTo(1);
        var of = days[1].GetProperty("leftovers");
        await Assert.That(of.GetProperty("sourceDay").GetString()).IsEqualTo("2026-12-15");
        await Assert.That(of.GetProperty("recipeId").GetGuid()).IsEqualTo(kept);
        await Assert.That(of.GetProperty("title").GetString()).IsEqualTo("Chili");
    }

    [Test]
    public async Task Proposing_sends_the_preferences_and_answers_each_with_whether_the_week_meets_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposeWeek>(c =>
                c.Preferences!.Count == 4
                && c.Preferences[0]
                    == new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("Soup"), 1, 2)
                && c.Preferences[1]
                    == new WeekPreference(
                        PreferenceKind.Day,
                        MealKind.FromGroup(FoodCategory.Seafood),
                        Day: Tuesday
                    )
                && c.Preferences[2] == new WeekPreference(PreferenceKind.UseFood, FoodId: "spinach")
                && c.Preferences[3]
                    == new WeekPreference(PreferenceKind.Nights, MealKind.Meatless, 0)
            )
            .RespondWith(
                Result.Ok(
                    new WeekProposal(
                        [],
                        0,
                        [
                            new PreferenceOutcome(
                                new WeekPreference(
                                    PreferenceKind.Nights,
                                    MealKind.FromTag("Soup"),
                                    1,
                                    2
                                ),
                                true,
                                1
                            ),
                            new PreferenceOutcome(
                                new WeekPreference(
                                    PreferenceKind.UseFood,
                                    FoodId: "spinach",
                                    FoodName: "Spinach"
                                ),
                                false
                            ),
                        ]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal",
                new
                {
                    days = new[] { "2026-12-15" },
                    today = "2026-12-14",
                    preferences = new object[]
                    {
                        new
                        {
                            kind = "nights",
                            meal = new { tag = "Soup" },
                            min = 1,
                            max = 2,
                        },
                        new
                        {
                            kind = "day",
                            meal = new { group = "Seafood" },
                            day = "2026-12-15",
                        },
                        new { kind = "use-food", foodId = "spinach" },
                        new { kind = "nights", meal = new { meatless = true } },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var answered = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "preferences"
        );
        await Assert.That(answered.GetArrayLength()).IsEqualTo(2);
        await Assert.That(answered[0].GetProperty("kind").GetString()).IsEqualTo("nights");
        await Assert
            .That(answered[0].GetProperty("meal").GetProperty("tag").GetString())
            .IsEqualTo("Soup");
        await Assert.That(answered[0].GetProperty("min").GetInt32()).IsEqualTo(1);
        await Assert.That(answered[0].GetProperty("met").GetBoolean()).IsTrue();
        await Assert.That(answered[0].GetProperty("found").GetInt32()).IsEqualTo(1);
        await Assert.That(answered[1].GetProperty("kind").GetString()).IsEqualTo("use-food");
        await Assert.That(answered[1].GetProperty("foodName").GetString()).IsEqualTo("Spinach");
        await Assert.That(answered[1].GetProperty("met").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Reading_wishes_sends_the_days_and_the_text_and_answers_what_was_understood()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReadWeekWishes>(c =>
                c.Monday == Monday
                && c.Days.SequenceEqual(new[] { Tuesday })
                && c.Text == "one soup night, no mushroom, Tuesday in 30 minutes, cheap"
            )
            .RespondWith(
                Result.Ok(
                    new WeekWishes(
                        [
                            new WeekPreference(
                                PreferenceKind.Nights,
                                MealKind.FromTag("Soup"),
                                1,
                                null
                            ),
                            new WeekPreference(
                                PreferenceKind.AvoidFood,
                                FoodId: "mushroom",
                                FoodName: "Mushroom"
                            ),
                        ],
                        [new WishNightLimit(Tuesday, 30)],
                        ["cheap"],
                        [new WishContradiction(WishContradictionKind.FoodBoth, [0, 1])]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/wishes",
                new
                {
                    days = new[] { "2026-12-15" },
                    text = "one soup night, no mushroom, Tuesday in 30 minutes, cheap",
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        var preferences = read.GetProperty("preferences");
        await Assert.That(preferences.GetArrayLength()).IsEqualTo(2);
        await Assert.That(preferences[0].GetProperty("kind").GetString()).IsEqualTo("nights");
        await Assert
            .That(preferences[0].GetProperty("meal").GetProperty("tag").GetString())
            .IsEqualTo("Soup");
        await Assert.That(preferences[0].GetProperty("met").GetBoolean()).IsFalse();
        await Assert.That(preferences[1].GetProperty("foodName").GetString()).IsEqualTo("Mushroom");
        await Assert
            .That(read.GetProperty("nightLimits")[0].GetProperty("day").GetString())
            .IsEqualTo("2026-12-15");
        await Assert
            .That(read.GetProperty("nightLimits")[0].GetProperty("minutes").GetInt32())
            .IsEqualTo(30);
        await Assert.That(read.GetProperty("notUnderstood")[0].GetString()).IsEqualTo("cheap");
        await Assert
            .That(read.GetProperty("conflicts")[0].GetProperty("kind").GetString())
            .IsEqualTo("food-both");
        await Assert
            .That(read.GetProperty("conflicts")[0].GetProperty("preferences")[1].GetInt32())
            .IsEqualTo(1);
    }

    [Test]
    public async Task Kept_picks_that_break_the_rules_of_their_night_are_a_409_naming_each_with_its_faults()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposeWeek>()
            .RespondWith(
                Result.Fail<WeekProposal>(
                    new LockedPicksRefused([
                        new CheckedMeal(
                            0,
                            new PlanCheckMeal(Tuesday, RecipeId, []),
                            "Satay",
                            [
                                new PlanFault(
                                    new NightFault(
                                        NightFaultKind.Allergy,
                                        Robin,
                                        "Robin",
                                        "peanut"
                                    ),
                                    true
                                ),
                                new PlanFault(
                                    new NightFault(
                                        NightFaultKind.OverTime,
                                        Minutes: 90,
                                        BudgetMinutes: 30
                                    ),
                                    false
                                ),
                            ]
                        ),
                    ])
                )
            );

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest("Propose"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:locked-pick-breaks-night-rules");
        var meal = problem.GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("day").GetString()).IsEqualTo("2026-12-15");
        await Assert.That(meal.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Satay");
        var allergy = meal.GetProperty("faults")[0];
        await Assert.That(allergy.GetProperty("kind").GetString()).IsEqualTo("allergy");
        await Assert.That(allergy.GetProperty("eaterName").GetString()).IsEqualTo("Robin");
        await Assert.That(allergy.GetProperty("food").GetString()).IsEqualTo("peanut");
        var time = meal.GetProperty("faults")[1];
        await Assert.That(time.GetProperty("kind").GetString()).IsEqualTo("over-time");
        await Assert.That(time.GetProperty("minutes").GetInt32()).IsEqualTo(90);
        await Assert.That(time.GetProperty("limitMinutes").GetInt32()).IsEqualTo(30);
    }

    [Test]
    public async Task Accepting_sends_a_picks_leftovers_and_scale()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AcceptWeekProposal>(c =>
                c.Picks.Count == 2
                && c.Picks[0].Scale == "2"
                && !c.Picks[0].Leftovers
                && c.Picks[1].Scale is null
                && c.Picks[1].Leftovers
                && c.Picks[1].RecipeId == RecipeId
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal/accepted",
                new
                {
                    picks = new object[]
                    {
                        new
                        {
                            day = "2026-12-15",
                            recipeId = RecipeId,
                            scale = 2,
                        },
                        new
                        {
                            day = "2026-12-17",
                            recipeId = RecipeId,
                            leftovers = true,
                        },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Accepting_a_proposal_sends_each_pick_and_is_a_200_of_the_week()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AcceptWeekProposal>(c =>
                c.Monday == Monday
                && c.Picks.Count == 1
                && c.Picks[0].Day == Tuesday
                && c.Picks[0].RecipeId == RecipeId
                && c.Picks[0].EaterIds!.SequenceEqual(new[] { Robin })
            )
            .RespondWith(Result.Ok(CreateWeekView(CreateRecipeMealView())));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/proposal/accepted",
                new
                {
                    picks = new[]
                    {
                        new
                        {
                            day = "2026-12-15",
                            recipeId = RecipeId,
                            eaterIds = new[] { Robin },
                        },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task When_a_recipe_is_next_planned_is_a_200_of_the_date_or_of_none()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var planned = site.Bus.WhenInvokedMessageOf<GetNextPlannedDay>(q =>
            q.RecipeId == RecipeId && q.From == Tuesday
        );
        planned.RespondWith(Result.Ok<DateOnly?>(Monday.AddDays(3)));
        site.Bus.WhenInvokedMessageOf<GetNextPlannedDay>(q => q.From == Monday)
            .RespondWith(Result.Ok<DateOnly?>(null));
        var recipePlanned = $"/api/households/{Household}/recipes/{RecipeId}/planned";

        var some = await (
            await site.CreateClient(Sam).GetAsync($"{recipePlanned}?from=2026-12-15")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var none = await (
            await site.CreateClient(Sam).GetAsync($"{recipePlanned}?from=2026-12-14")
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(some.GetProperty("on").GetString()).IsEqualTo("2026-12-17");
        await Assert.That(none.GetProperty("on").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    [MethodDataSource(nameof(ListRefusals))]
    public async Task Each_refusal_is_its_problem_with_its_status(
        string endpoint,
        string slug,
        int status,
        string? reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, CreateRefusal(slug, reason));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        await Assert
            .That(problem.TryGetProperty("reason", out var given) ? given.GetString() : null)
            .IsEqualTo(reason);
    }

    public static IEnumerable<(string, string, int, string?)> ListRefusals() =>
        [
            ("Get", "week-invalid", 400, "not-monday"),
            ("Get", "week-invalid", 400, "out-of-range"),
            ("Add", "planned-place-invalid", 400, "day-outside-week"),
            ("Place", "planned-place-invalid", 400, "position-below-zero"),
            ("Add", "planned-meal-kind-invalid", 400, null),
            ("Add", "planned-meal-scale-invalid", 400, null),
            ("Change", "planned-meal-note-too-long", 400, null),
            ("Add", "planned-meal-title-invalid", 400, null),
            ("Change", "planned-meal-eaters-invalid", 400, "empty"),
            ("Change", "planned-meal-eaters-invalid", 400, "unknown"),
            ("Change", "planned-meal-eaters-invalid", 400, "repeated"),
            ("Add", "leftovers-source-invalid", 400, null),
            ("Add", "plan-day-full", 409, null),
            ("Add", "leftovers-before-source", 409, "leftovers-before-source"),
            ("Place", "leftovers-before-source", 409, "source-after-leftovers"),
            ("Add", "no-such-recipe", 404, null),
            ("Remove", "no-such-planned-meal", 404, null),
            ("Skip", "planned-meal-not-a-recipe-meal", 409, null),
            ("Skip", "planned-meal-in-the-future", 409, null),
            ("Skip", "planned-meal-already-recorded", 409, null),
            ("Shop", "no-recipe-meals-to-shop", 400, null),
            ("Preview", "week-invalid", 400, "not-monday"),
            ("Preview", "no-such-planned-meal", 404, null),
            ("Preview", "no-such-recipe", 404, null),
            ("Propose", "proposal-days-invalid", 400, null),
            ("Propose", "proposal-without-too-long", 400, null),
            ("Propose", "proposal-budget-invalid", 400, null),
            ("Propose", "proposal-leftovers-invalid", 400, null),
            ("Propose", "proposal-preference-invalid", 400, null),
            ("Wishes", "wish-text-invalid", 400, null),
            ("Wishes", "model-budget-spent", 429, null),
            ("Wishes", "model-answer-not-usable", 502, null),
            ("Wishes", "model-unavailable", 503, null),
            ("Accept", "proposal-picks-invalid", 400, "empty"),
            ("Accept", "proposal-picks-invalid", 400, "too-many"),
            ("Accept", "proposal-picks-invalid", 400, "recipe-repeated"),
            ("Accept", "no-such-recipe", 404, null),
            ("Planned", "no-such-recipe", 404, null),
        ];

    [Test]
    public async Task A_proposal_with_picks_refused_answers_with_the_first_refusal()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AcceptWeekProposal>()
            .RespondWith(
                Result.Fail<WeekPlanView>(
                    new ProposalPicksRefused([
                        new ProposalPickRefusal(1, new PlanDayFull(12)),
                        new ProposalPickRefusal(2, new NoSuchRecipe()),
                    ])
                )
            );

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest("Accept"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:plan-day-full");
    }

    [Test]
    public async Task Picks_refused_for_an_allergy_are_a_409_naming_every_meal_with_its_eater_and_food()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AcceptWeekProposal>()
            .RespondWith(
                Result.Fail<WeekPlanView>(
                    new ProposalPicksRefused([
                        new ProposalPickRefusal(
                            1,
                            new PickHasAllergyConflict(
                                new CheckedMeal(
                                    1,
                                    new PlanCheckMeal(Tuesday, RecipeId, []),
                                    "Satay",
                                    [
                                        new PlanFault(
                                            new NightFault(
                                                NightFaultKind.Allergy,
                                                Robin,
                                                "Robin",
                                                "peanut"
                                            ),
                                            true
                                        ),
                                    ]
                                )
                            )
                        ),
                    ])
                )
            );

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest("Accept"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:plan-has-allergy-conflict");
        var meal = problem.GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("index").GetInt32()).IsEqualTo(1);
        await Assert.That(meal.GetProperty("day").GetString()).IsEqualTo("2026-12-15");
        await Assert.That(meal.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Satay");
        var conflict = meal.GetProperty("conflicts")[0];
        await Assert.That(conflict.GetProperty("eaterId").GetGuid()).IsEqualTo(Robin);
        await Assert.That(conflict.GetProperty("eaterName").GetString()).IsEqualTo("Robin");
        await Assert.That(conflict.GetProperty("food").GetString()).IsEqualTo("peanut");
    }

    [Test]
    public async Task A_monday_that_is_not_a_date_is_a_400_and_asks_nothing_of_the_plan()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/week-plans/not-a-date");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(site.Bus.Invoked.Select(i => ((Wolverine.Envelope)i).Message))
            .DoesNotContain(m => m is GetWeekPlan);
    }

    [Test]
    public async Task A_from_that_is_not_a_date_is_a_400_and_asks_nothing_of_the_plan()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/recipes/{RecipeId}/planned?from=tomorrow");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(site.Bus.Invoked.Select(i => ((Wolverine.Envelope)i).Message))
            .DoesNotContain(m => m is GetNextPlannedDay);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_week_plan_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_week_plan_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_plan(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "Get",
            "Add",
            "Change",
            "Place",
            "Remove",
            "Skip",
            "Shop",
            "Preview",
            "Propose",
            "Wishes",
            "Accept",
            "Planned",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "Get" => (HttpMethod.Get, Root, null),
            "Add" => (
                HttpMethod.Post,
                $"{Root}/meals",
                (object?)new { day = "2026-12-15", kind = "EatingOut" }
            ),
            "Change" => (HttpMethod.Put, $"{Root}/meals/{MealId}", new { }),
            "Place" => (
                HttpMethod.Put,
                $"{Root}/meals/{MealId}/place",
                new { day = "2026-12-15", position = 0 }
            ),
            "Remove" => (HttpMethod.Delete, $"{Root}/meals/{MealId}", null),
            "Skip" => (
                HttpMethod.Put,
                $"{Root}/meals/{MealId}/skipped",
                new { skipped = true, today = "2026-12-16" }
            ),
            "Shop" => (
                HttpMethod.Post,
                $"{Root}/shopping-list",
                new { mealIds = new[] { MealId } }
            ),
            "Preview" => (
                HttpMethod.Post,
                $"{Root}/shopping-list/preview",
                new { mealIds = new[] { MealId } }
            ),
            "Propose" => (
                HttpMethod.Post,
                $"{Root}/proposal",
                new { days = new[] { "2026-12-15" }, today = "2026-12-14" }
            ),
            "Wishes" => (
                HttpMethod.Post,
                $"{Root}/wishes",
                new { days = new[] { "2026-12-15" }, text = "soup" }
            ),
            "Accept" => (
                HttpMethod.Post,
                $"{Root}/proposal/accepted",
                new
                {
                    picks = new[]
                    {
                        new
                        {
                            day = "2026-12-15",
                            recipeId = RecipeId,
                            eaterIds = new[] { Robin },
                        },
                    },
                }
            ),
            "Planned" => (
                HttpMethod.Get,
                $"/api/households/{Household}/recipes/{RecipeId}/planned?from=2026-12-15",
                null
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    private static void Answer(EdgeOnlySite site, string endpoint, IError refusal)
    {
        var week = Result.Fail<WeekPlanView>(refusal);
        switch (endpoint)
        {
            case "Get":
                site.Bus.WhenInvokedMessageOf<GetWeekPlan>().RespondWith(week);
                break;
            case "Add":
                site.Bus.WhenInvokedMessageOf<AddPlannedMeal>().RespondWith(week);
                break;
            case "Change":
                site.Bus.WhenInvokedMessageOf<UpdatePlannedMeal>().RespondWith(week);
                break;
            case "Place":
                site.Bus.WhenInvokedMessageOf<MovePlannedMeal>().RespondWith(week);
                break;
            case "Remove":
                site.Bus.WhenInvokedMessageOf<RemovePlannedMeal>().RespondWith(week);
                break;
            case "Skip":
                site.Bus.WhenInvokedMessageOf<SetPlannedMealSkipped>().RespondWith(week);
                break;
            case "Accept":
                site.Bus.WhenInvokedMessageOf<AcceptWeekProposal>().RespondWith(week);
                break;
            case "Shop":
                site.Bus.WhenInvokedMessageOf<AddWeekToShoppingList>()
                    .RespondWith(Result.Fail<WeekAddedToShoppingList>(refusal));
                break;
            case "Preview":
                site.Bus.WhenInvokedMessageOf<PreviewWeekOnShoppingList>()
                    .RespondWith(Result.Fail<WeekShoppingPreview>(refusal));
                break;
            case "Propose":
                site.Bus.WhenInvokedMessageOf<ProposeWeek>()
                    .RespondWith(Result.Fail<WeekProposal>(refusal));
                break;
            case "Wishes":
                site.Bus.WhenInvokedMessageOf<ReadWeekWishes>()
                    .RespondWith(Result.Fail<WeekWishes>(refusal));
                break;
            case "Planned":
                site.Bus.WhenInvokedMessageOf<GetNextPlannedDay>()
                    .RespondWith(Result.Fail<DateOnly?>(refusal));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? reason) =>
        slug switch
        {
            "week-invalid" => new WeekInvalid(
                reason == "not-monday" ? WeekProblem.NotMonday : WeekProblem.OutOfRange
            ),
            "planned-place-invalid" => new PlannedPlaceInvalid(reason == "day-outside-week"),
            "planned-meal-kind-invalid" => new PlannedMealKindInvalid(),
            "planned-meal-scale-invalid" => new PlannedMealScaleInvalid(1000),
            "planned-meal-note-too-long" => new PlannedMealNoteTooLong(200),
            "planned-meal-title-invalid" => new PlannedMealTitleInvalid(100),
            "planned-meal-eaters-invalid" => new PlannedMealEatersInvalid(
                reason switch
                {
                    "empty" => PlannedMealEatersProblem.Empty,
                    "unknown" => PlannedMealEatersProblem.Unknown,
                    _ => PlannedMealEatersProblem.Repeated,
                }
            ),
            "leftovers-source-invalid" => new LeftoversSourceInvalid(),
            "plan-day-full" => new PlanDayFull(12),
            "leftovers-before-source" => new LeftoversBeforeSource(
                reason == "source-after-leftovers"
            ),
            "no-such-recipe" => new NoSuchRecipe(),
            "no-such-planned-meal" => new NoSuchPlannedMeal(),
            "planned-meal-not-a-recipe-meal" => new PlannedMealNotRecipeMeal(),
            "planned-meal-in-the-future" => new PlannedMealInTheFuture(),
            "planned-meal-already-recorded" => new PlannedMealAlreadyRecorded(),
            "no-recipe-meals-to-shop" => new NoRecipeMealsToShop(),
            "proposal-days-invalid" => new ProposalDaysInvalid(),
            "proposal-without-too-long" => new ProposalWithoutTooLong(100),
            "proposal-budget-invalid" => new ProposalBudgetInvalid(5, 600),
            "proposal-leftovers-invalid" => new ProposalLeftoversInvalid(2),
            "proposal-preference-invalid" => new ProposalPreferenceInvalid(
                PreferenceProblem.UnknownTag
            ),
            "wish-text-invalid" => new WishTextInvalid(500),
            "model-budget-spent" => new ModelBudgetSpent(1.5m, 1m),
            "model-answer-not-usable" => new ModelAnswerNotUsable("not json"),
            "model-unavailable" => new ModelUnavailable("no model"),
            "proposal-picks-invalid" => new ProposalPicksInvalid(
                reason switch
                {
                    "empty" => ProposalPicksProblem.Empty,
                    "too-many" => ProposalPicksProblem.TooMany,
                    _ => ProposalPicksProblem.RecipeRepeated,
                }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
