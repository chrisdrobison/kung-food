using System.Net;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;
using LiveShoppingController = KungFood.Web.Controllers.ShoppingController;
using LiveWeekPlansController = KungFood.Web.Controllers.WeekPlansController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes and week plans held in memory and a household of two eaters.
public class WeekPlansOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly DateOnly Week = new(2026, 12, 14);
    private static readonly DateOnly Tuesday = new(2026, 12, 15);
    private static readonly DateOnly Friday = new(2026, 12, 18);

    [Test]
    public async Task A_week_nobody_planned_reads_as_an_empty_200_with_the_households_eaters()
    {
        using var site = Site();

        var read = await Plans(site).Get(Household, Week, CancellationToken.None);

        await Assert.That(StatusOf(read)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(read), Json))
            .IsEqualTo(
                $$"""{"week":"2026-12-14","eaters":[{"id":"{{Account}}","name":"Sam"},{"id":"{{Robin}}","name":"Robin"}],"meals":[],"addedToShoppingAt":null,"householdAvoidsFoods":false}"""
            );
    }

    [Test]
    public async Task Adding_a_recipe_to_Tuesday_is_a_200_that_shows_the_whole_week_with_everyone_eating()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");

        var added = await Add(
            site,
            $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}","scale":{"numerator":2,"denominator":1},"note":" Hot "}"""
        );

        var meal = ValueOf(added).Meals.Single();
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(meal with { Id = Guid.Empty }, Json))
            .IsEqualTo(
                $$"""{"id":"00000000-0000-0000-0000-000000000000","day":"2026-12-15","position":0,"kind":"Recipe","recipeGone":false,"scale":{"numerator":2,"denominator":1},"eaterIds":["{{Account}}","{{Robin}}"],"everyone":true,"foodConflicts":[],"outcome":{"kind":"None"},"recipeId":"{{chili}}","title":"Chili","note":"Hot"}"""
            );
        var again = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None));
        await Assert.That(again.Meals.Single().Id).IsEqualTo(meal.Id);
    }

    [Test]
    public async Task A_meal_names_the_foods_its_eaters_do_not_eat_and_the_week_says_someone_keeps_foods()
    {
        using var site = Site();
        site.Services.GetRequiredService<HouseholdOfTwo>().RobinFoods =
        [
            new EaterFoodExclusion("peanut", Domain.Eaters.FoodExclusionKind.Allergy),
        ];
        var satay = await MakeRecipe(
            site,
            "Satay",
            new { text = "1/2 cup peanuts" },
            new { text = "2 apples" }
        );

        var added = await Add(
            site,
            $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{satay}}"}"""
        );

        var week = ValueOf(added);
        var line = ValueOf(await Recipes(site).Get(Household, satay, CancellationToken.None))
            .IngredientGroups![0]
            .Lines[0]
            .Id;
        await Assert.That(week.HouseholdAvoidsFoods).IsTrue();
        await Assert
            .That(JsonSerializer.Serialize(week.Meals.Single().FoodConflicts, Json))
            .IsEqualTo(
                $$"""[{"eaterId":"{{Robin}}","eaterName":"Robin","food":"peanut","foodName":"Peanut","kind":"Allergy","lineIds":["{{line}}"]}]"""
            );
    }

    [Test]
    public async Task Eating_out_has_no_recipe_id_and_no_title()
    {
        using var site = Site();

        var added = await Add(site, """{"day":"2026-12-16","kind":"EatingOut"}""");

        await Assert
            .That(
                JsonSerializer.Serialize(
                    ValueOf(added).Meals.Single() with
                    {
                        Id = Guid.Empty,
                    },
                    Json
                )
            )
            .IsEqualTo(
                $$$"""{"id":"00000000-0000-0000-0000-000000000000","day":"2026-12-16","position":0,"kind":"EatingOut","recipeGone":false,"scale":{"numerator":1,"denominator":1},"eaterIds":["{{{Account}}}","{{{Robin}}}"],"everyone":true,"foodConflicts":[],"outcome":{"kind":"None"}}"""
            );
    }

    [Test]
    public async Task Changing_a_meal_replaces_its_scale_eaters_and_note()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");
        var meal = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}""")
        )
            .Meals.Single();

        var changed = await Plans(site)
            .Change(
                Household,
                Week,
                meal.Id,
                Body<PlannedMealChanges>(
                    $$"""{"scale":{"numerator":3,"denominator":2},"eaterIds":["{{Robin}}"],"note":"Mild"}"""
                ),
                CancellationToken.None
            );

        var shown = ValueOf(changed).Meals.Single();
        await Assert.That(StatusOf(changed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(shown.Scale).IsEqualTo(new Fraction(3, 2));
        await Assert.That(shown.EaterIds).IsEquivalentTo([Robin]);
        await Assert.That(shown.Everyone).IsFalse();
        await Assert.That(shown.Note).IsEqualTo("Mild");
    }

    [Test]
    public async Task Moving_a_meal_places_it_on_another_day_and_removing_one_takes_it_off()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");
        var soup = await MakeRecipe(site, "Soup");
        var first = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}""")
        )
            .Meals.Single();
        await Add(site, $$"""{"day":"2026-12-18","kind":"Recipe","recipeId":"{{soup}}"}""");

        var moved = await Plans(site)
            .Place(
                Household,
                Week,
                first.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-18","position":0}"""),
                CancellationToken.None
            );
        var removed = await Plans(site).Remove(Household, Week, first.Id, CancellationToken.None);

        await Assert.That(StatusOf(moved)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(ValueOf(moved).Meals.Select(m => (m.Title!, m.Day, m.Position)))
            .IsEquivalentTo([("Chili", Friday, 0), ("Soup", Friday, 1)]);
        await Assert.That(StatusOf(removed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(removed).Meals.Select(m => m.Title!)).IsEquivalentTo(["Soup"]);
    }

    [Test]
    public async Task A_meal_whose_recipe_was_deleted_stays_and_says_so()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");
        await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}""");

        await Recipes(site).Delete(Household, chili, CancellationToken.None);

        var meal = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
            .Meals.Single();
        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.RecipeId).IsEqualTo(chili);
    }

    [Test]
    public async Task A_day_that_is_not_a_Monday_is_a_400_week_invalid_with_its_reason()
    {
        using var site = Site();

        var read = await Plans(site).Get(Household, Tuesday, CancellationToken.None);

        await Assert.That(StatusOf(read)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(ProblemOf(read).Type).IsEqualTo("urn:kungfood:problem:week-invalid");
        await Assert.That(ProblemOf(read).Extensions["reason"]).IsEqualTo("not-monday");
    }

    [Test]
    [Arguments("""{"day":"2026-12-21","kind":"EatingOut"}""", "planned-place-invalid")]
    [Arguments("""{"day":"2026-12-15","kind":"Recipe"}""", "planned-meal-kind-invalid")]
    [Arguments(
        """{"day":"2026-12-15","kind":"EatingOut","note":"%LONG%"}""",
        "planned-meal-note-too-long"
    )]
    [Arguments(
        """{"day":"2026-12-15","kind":"EatingOut","eaterIds":[]}""",
        "planned-meal-eaters-invalid"
    )]
    [Arguments(
        """{"day":"2026-12-15","kind":"EatingOut","eaterIds":["00000000-0000-0000-0000-000000000001"]}""",
        "planned-meal-eaters-invalid"
    )]
    [Arguments(
        """{"day":"2026-12-15","kind":"EatingOut","scale":{"numerator":0,"denominator":1}}""",
        "planned-meal-scale-invalid"
    )]
    public async Task A_meal_that_breaks_a_rule_is_a_400_with_its_problem_and_plans_nothing(
        string body,
        string problem
    )
    {
        using var site = Site();

        var added = await Add(site, body.Replace("%LONG%", new string('x', 201)));

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(ProblemOf(added).Type).IsEqualTo($"urn:kungfood:problem:{problem}");
        await Assert
            .That(ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None)).Meals)
            .IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_not_in_the_household_is_a_404()
    {
        using var site = Site();

        var added = await Add(
            site,
            $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{Guid.NewGuid()}}"}"""
        );

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(added).Type).IsEqualTo("urn:kungfood:problem:no-such-recipe");
    }

    [Test]
    public async Task A_thirteenth_meal_on_a_day_is_a_409()
    {
        using var site = Site();
        for (var meal = 0; meal < 12; meal++)
            await Add(site, """{"day":"2026-12-15","kind":"EatingOut"}""");

        var added = await Add(site, """{"day":"2026-12-15","kind":"EatingOut"}""");

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(added).Type).IsEqualTo("urn:kungfood:problem:plan-day-full");
    }

    [Test]
    public async Task Changing_moving_or_removing_a_meal_that_is_not_there_is_a_404_and_a_bad_place_is_a_400()
    {
        using var site = Site();
        var meal = ValueOf(await Add(site, """{"day":"2026-12-15","kind":"EatingOut"}"""))
            .Meals.Single();
        var missing = Guid.NewGuid();

        var changed = await Plans(site)
            .Change(
                Household,
                Week,
                missing,
                Body<PlannedMealChanges>("{}"),
                CancellationToken.None
            );
        var moved = await Plans(site)
            .Place(
                Household,
                Week,
                missing,
                Body<PlannedMealPlace>("""{"day":"2026-12-16","position":0}"""),
                CancellationToken.None
            );
        var removed = await Plans(site).Remove(Household, Week, missing, CancellationToken.None);
        var outside = await Plans(site)
            .Place(
                Household,
                Week,
                meal.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-21","position":0}"""),
                CancellationToken.None
            );
        var below = await Plans(site)
            .Place(
                Household,
                Week,
                meal.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-16","position":-1}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(changed)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(changed).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-planned-meal");
        await Assert.That(StatusOf(moved)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(removed)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(outside)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(ProblemOf(outside).Extensions["reason"]).IsEqualTo("day-outside-week");
        await Assert.That(ProblemOf(below).Extensions["reason"]).IsEqualTo("position-below-zero");
    }

    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_plan_nor_plans_our_recipe()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");
        var meal = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}""")
        )
            .Meals.Single();
        var theirs = Plans(site, Elsewhere);

        var read = await theirs.Get(Elsewhere, Week, CancellationToken.None);
        var added = await theirs.Add(
            Elsewhere,
            Week,
            Body<NewPlannedMeal>(
                $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}"""
            ),
            CancellationToken.None
        );
        var changed = await theirs.Change(
            Elsewhere,
            Week,
            meal.Id,
            Body<PlannedMealChanges>("{}"),
            CancellationToken.None
        );
        var moved = await theirs.Place(
            Elsewhere,
            Week,
            meal.Id,
            Body<PlannedMealPlace>("""{"day":"2026-12-16","position":0}"""),
            CancellationToken.None
        );
        var removed = await theirs.Remove(Elsewhere, Week, meal.Id, CancellationToken.None);
        var planned = await theirs.GetPlanned(Elsewhere, chili, Week, CancellationToken.None);

        await Assert.That(ValueOf(read).Meals).IsEmpty();
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(changed)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(moved)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(removed)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(planned)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(
                ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
                    .Meals.Single()
                    .Id
            )
            .IsEqualTo(meal.Id);
    }

    [Test]
    public async Task The_next_planned_day_of_a_recipe_is_the_first_on_or_after_the_date_given_or_none()
    {
        using var site = Site();
        var chili = await MakeRecipe(site, "Chili");
        var soup = await MakeRecipe(site, "Soup");
        await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{chili}}"}""");
        await Add(site, $$"""{"day":"2026-12-18","kind":"Recipe","recipeId":"{{chili}}"}""");

        var onTuesday = await Plans(site)
            .GetPlanned(Household, chili, Tuesday, CancellationToken.None);
        var afterTuesday = await Plans(site)
            .GetPlanned(Household, chili, Tuesday.AddDays(1), CancellationToken.None);
        var afterFriday = await Plans(site)
            .GetPlanned(Household, chili, Friday.AddDays(1), CancellationToken.None);
        var neverPlanned = await Plans(site)
            .GetPlanned(Household, soup, Week, CancellationToken.None);
        var unknown = await Plans(site)
            .GetPlanned(Household, Guid.NewGuid(), Week, CancellationToken.None);

        await Assert
            .That(JsonSerializer.Serialize(ValueOf(onTuesday), Json))
            .IsEqualTo("""{"on":"2026-12-15"}""");
        await Assert.That(ValueOf(afterTuesday).On).IsEqualTo(Friday);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(afterFriday), Json))
            .IsEqualTo("""{"on":null}""");
        await Assert.That(ValueOf(neverPlanned).On).IsNull();
        await Assert.That(StatusOf(unknown)).IsEqualTo(StatusCodes.Status404NotFound);
    }

    [Test]
    public async Task Adding_the_week_to_the_shopping_list_is_a_200_that_sums_a_recipe_planned_twice_and_says_when_the_week_was_added()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Flour(2));
        var tuesday = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{bread}}"}""")
        )
            .Meals.Single();
        var friday = ValueOf(
            await Add(
                site,
                $$$"""{"day":"2026-12-18","kind":"Recipe","recipeId":"{{{bread}}}","scale":{"numerator":2,"denominator":1}}"""
            )
        )
            .Meals.Single(m => m.Day == Friday);

        var added = await AddToShoppingList(site, tuesday.Id, friday.Id);

        var answer = ValueOf(added);
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(answer.RecipesAdded).IsEqualTo(1);
        await Assert.That(answer.ReplacedRecipeIds).IsEmpty();
        await Assert.That(answer.ShoppingListVersion).IsEqualTo(1);
        await Assert.That(answer.Week.AddedToShoppingAt).IsNotNull();
        var list = ValueOf(await Listed(site));
        var flour = list.Aisles.SelectMany(a => a.Items).Single();
        await Assert.That(flour.Contributions.Single().Scale).IsEqualTo(new Fraction(3, 1));
        await Assert.That(list.Version).IsEqualTo(1);
        await Assert
            .That(
                ValueOf(
                    await Plans(site).Get(Household, Week, CancellationToken.None)
                ).AddedToShoppingAt
            )
            .IsEqualTo(answer.Week.AddedToShoppingAt);
    }

    [Test]
    public async Task Adding_a_recipe_that_is_already_on_the_list_names_it_as_replaced()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Flour(2));
        var meal = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{bread}}"}""")
        )
            .Meals.Single();

        await AddToShoppingList(site, meal.Id);
        var again = await AddToShoppingList(site, meal.Id);

        await Assert.That(ValueOf(again).ReplacedRecipeIds).IsEquivalentTo([bread]);
        await Assert.That(ValueOf(again).ShoppingListVersion).IsEqualTo(2);
    }

    [Test]
    public async Task Naming_no_recipe_meal_is_a_400_and_a_meal_the_week_does_not_have_is_a_404_and_the_list_stays_empty()
    {
        using var site = Site();
        var eatingOut = ValueOf(await Add(site, """{"day":"2026-12-16","kind":"EatingOut"}"""))
            .Meals.Single();

        var nothing = await AddToShoppingList(site);
        var skipped = await AddToShoppingList(site, eatingOut.Id);
        var unknown = await AddToShoppingList(site, Guid.NewGuid());
        var notMonday = await Plans(site)
            .AddToShoppingList(
                Household,
                Tuesday,
                Body<AddWeekToShoppingListRequest>($$"""{"mealIds":["{{eatingOut.Id}}"]}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(nothing)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(nothing).Type)
            .IsEqualTo("urn:kungfood:problem:no-recipe-meals-to-shop");
        await Assert.That(StatusOf(skipped)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(StatusOf(unknown)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(unknown).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-planned-meal");
        await Assert.That(StatusOf(notMonday)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(ValueOf(await Listed(site)).Version).IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_cannot_add_our_week_to_a_list_and_our_list_is_unchanged()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Flour(2));
        var meal = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{bread}}"}""")
        )
            .Meals.Single();

        var theirs = await Plans(site, Elsewhere)
            .AddToShoppingList(
                Elsewhere,
                Week,
                Body<AddWeekToShoppingListRequest>($$"""{"mealIds":["{{meal.Id}}"]}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(theirs)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ValueOf(await Listed(site)).Version).IsEqualTo(0);
        await Assert
            .That(
                ValueOf(
                    await Plans(site).Get(Household, Week, CancellationToken.None)
                ).AddedToShoppingAt
            )
            .IsNull();
    }

    private static object Flour(long cups) =>
        new
        {
            text = $"{cups} cups flour",
            quantity = new { numerator = cups, denominator = 1 },
            unit = "cup",
            food = "flour",
        };

    private static Task<ActionResult<WeekAddedToShoppingListDetail>> AddToShoppingList(
        WebApplicationFactory<Program> site,
        params Guid[] mealIds
    ) =>
        Plans(site)
            .AddToShoppingList(
                Household,
                Week,
                new AddWeekToShoppingListRequest(mealIds),
                CancellationToken.None
            );

    private static Task<ActionResult<ShoppingListDetail>> Listed(
        WebApplicationFactory<Program> site
    )
    {
        var http = HttpOf(site, Household);
        return new LiveShoppingController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        }.Get(Household, CancellationToken.None);
    }

    [Test]
    public async Task Leftovers_name_their_source_and_raise_its_scale_in_the_same_change()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();

        var added = await Add(
            site,
            $$$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{{source.Id}}}","sourceScale":{"numerator":2,"denominator":1}}"""
        );

        var meals = ValueOf(added).Meals;
        var leftovers = meals.Single(m => m.Kind == PlannedMealType.Leftovers);
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(leftovers with { Id = Guid.Empty }, Json))
            .IsEqualTo(
                $$"""{"id":"00000000-0000-0000-0000-000000000000","day":"2026-12-17","position":0,"kind":"Leftovers","recipeGone":false,"scale":{"numerator":1,"denominator":1},"eaterIds":["{{Account}}","{{Robin}}"],"everyone":true,"foodConflicts":[],"outcome":{"kind":"None"},"recipeId":"{{dal}}","title":"Dal","leftoversOf":"{{source.Id}}","sourceDay":"2026-12-15"}"""
            );
        var raised = meals.Single(m => m.Id == source.Id);
        await Assert.That(raised.Scale).IsEqualTo(new Fraction(2, 1));
        await Assert.That(raised.LeftoverIds).IsEquivalentTo([leftovers.Id]);
    }

    [Test]
    public async Task Leftovers_without_a_source_scale_leave_the_source_alone()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();

        var added = await Add(
            site,
            $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{source.Id}}"}"""
        );

        await Assert
            .That(ValueOf(added).Meals.Single(m => m.Id == source.Id).Scale)
            .IsEqualTo(new Fraction(1, 1));
    }

    [Test]
    public async Task Leftovers_that_break_a_rule_are_refused_with_their_problem_and_plan_nothing()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();
        var eatingOut = ValueOf(await Add(site, """{"day":"2026-12-16","kind":"EatingOut"}"""))
            .Meals.Single(m => m.Kind == PlannedMealType.EatingOut);

        var before = await Add(
            site,
            $$$"""{"day":"2026-12-14","kind":"Leftovers","leftoversOf":"{{{source.Id}}}","sourceScale":{"numerator":2,"denominator":1}}"""
        );
        var ofEatingOut = await Add(
            site,
            $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{eatingOut.Id}}"}"""
        );
        var ofNothing = await Add(
            site,
            $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{Guid.NewGuid()}}"}"""
        );
        var withoutSource = await Add(site, """{"day":"2026-12-17","kind":"Leftovers"}""");
        var badScale = await Add(
            site,
            $$$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{{source.Id}}}","sourceScale":{"numerator":0,"denominator":1}}"""
        );

        await Assert.That(StatusOf(before)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(before).Type)
            .IsEqualTo("urn:kungfood:problem:leftovers-before-source");
        await Assert
            .That(ProblemOf(before).Extensions["reason"])
            .IsEqualTo("leftovers-before-source");
        await Assert.That(StatusOf(ofEatingOut)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(ofEatingOut).Type)
            .IsEqualTo("urn:kungfood:problem:leftovers-source-invalid");
        await Assert.That(StatusOf(ofNothing)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(ofNothing).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-planned-meal");
        await Assert
            .That(ProblemOf(withoutSource).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-kind-invalid");
        await Assert
            .That(ProblemOf(badScale).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-scale-invalid");
        var week = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None));
        await Assert.That(week.Meals.Count).IsEqualTo(2);
        await Assert
            .That(week.Meals.Single(m => m.Id == source.Id).Scale)
            .IsEqualTo(new Fraction(1, 1));
    }

    [Test]
    public async Task Moving_leftovers_before_their_meal_or_the_meal_after_them_is_a_409_with_which_was_moved()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();
        var leftovers = ValueOf(
            await Add(
                site,
                $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{source.Id}}"}"""
            )
        )
            .Meals.Single(m => m.Kind == PlannedMealType.Leftovers);

        var early = await Plans(site)
            .Place(
                Household,
                Week,
                leftovers.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-14","position":0}"""),
                CancellationToken.None
            );
        var late = await Plans(site)
            .Place(
                Household,
                Week,
                source.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-18","position":0}"""),
                CancellationToken.None
            );
        var fine = await Plans(site)
            .Place(
                Household,
                Week,
                leftovers.Id,
                Body<PlannedMealPlace>("""{"day":"2026-12-16","position":0}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(early)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(early).Type)
            .IsEqualTo("urn:kungfood:problem:leftovers-before-source");
        await Assert
            .That(ProblemOf(early).Extensions["reason"])
            .IsEqualTo("leftovers-before-source");
        await Assert.That(StatusOf(late)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(late).Extensions["reason"]).IsEqualTo("source-after-leftovers");
        await Assert.That(StatusOf(fine)).IsEqualTo(StatusCodes.Status200OK);
    }

    [Test]
    public async Task Removing_a_meal_takes_its_leftovers_with_it()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();
        await Add(
            site,
            $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{source.Id}}"}"""
        );
        await Add(
            site,
            $$"""{"day":"2026-12-18","kind":"Leftovers","leftoversOf":"{{source.Id}}"}"""
        );

        var removed = await Plans(site).Remove(Household, Week, source.Id, CancellationToken.None);

        await Assert.That(StatusOf(removed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(removed).Meals).IsEmpty();
    }

    [Test]
    public async Task Another_household_adding_leftovers_of_our_meal_gets_a_404()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var source = ValueOf(
            await Add(site, $$"""{"day":"2026-12-15","kind":"Recipe","recipeId":"{{dal}}"}""")
        )
            .Meals.Single();

        var theirs = await Plans(site, Elsewhere)
            .Add(
                Elsewhere,
                Week,
                Body<NewPlannedMeal>(
                    $$$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{{source.Id}}}","sourceScale":{"numerator":2,"denominator":1}}"""
                ),
                CancellationToken.None
            );

        await Assert.That(StatusOf(theirs)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(
                ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
                    .Meals.Single()
                    .Scale
            )
            .IsEqualTo(new Fraction(1, 1));
    }

    [Test]
    [Arguments("GET", "/week-plans/2026-12-14")]
    [Arguments("POST", "/week-plans/2026-12-14/meals")]
    [Arguments("POST", "/week-plans/2026-12-14/shopping-list")]
    [Arguments("POST", "/week-plans/2026-12-14/proposal")]
    [Arguments("POST", "/week-plans/2026-12-14/proposal/accepted")]
    [Arguments("PUT", "/week-plans/2026-12-14/meals/{id}")]
    [Arguments("PUT", "/week-plans/2026-12-14/meals/{id}/place")]
    [Arguments("DELETE", "/week-plans/2026-12-14/meals/{id}")]
    [Arguments("GET", "/recipes/{id}/planned?from=2026-12-14")]
    public async Task Every_week_plan_endpoint_refuses_a_signed_out_request(
        string method,
        string path
    )
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}{path.Replace("{id}", Guid.NewGuid().ToString())}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_proposal_names_a_pick_and_alternates_for_each_day_with_reasons_and_changes_nothing()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");
        var bean = await MakeRecipe(site, "Bean stew");

        var proposed = await Propose(
            site,
            """{"days":["2026-12-16","2026-12-17"],"today":"2026-12-15"}"""
        );

        await Assert.That(StatusOf(proposed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(proposed), Json))
            .IsEqualTo(
                $$"""{"days":[{"day":"2026-12-16","pick":{"recipeId":"{{apple}}","title":"Apple pie","reasons":["Never cooked"]},"alternates":[{"recipeId":"{{bean}}","title":"Bean stew","reasons":["Never cooked"]}]},{"day":"2026-12-17","pick":null,"alternates":[]}],"leftOut":0}"""
            );
        await Assert
            .That(ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None)).Meals)
            .IsEmpty();
    }

    [Test]
    public async Task A_proposal_leaves_out_the_recipes_in_without()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");
        await MakeRecipe(site, "Bean stew");

        var proposed = await Propose(
            site,
            $$"""{"days":["2026-12-16"],"today":"2026-12-15","without":["{{apple}}"]}"""
        );

        await Assert.That(ValueOf(proposed).Days.Single().Pick!.Title).IsEqualTo("Bean stew");
    }

    [Test]
    [Arguments("""{"days":[],"today":"2026-12-15"}""")]
    [Arguments("""{"days":["2026-12-16","2026-12-16"],"today":"2026-12-15"}""")]
    [Arguments("""{"days":["2026-12-21"],"today":"2026-12-15"}""")]
    [Arguments("""{"days":["2026-12-14"],"today":"2026-12-15"}""")]
    public async Task Days_that_are_none_repeated_outside_the_week_or_before_today_are_a_400(
        string body
    )
    {
        using var site = Site();

        var proposed = await Propose(site, body);

        await Assert.That(StatusOf(proposed)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(proposed).Type)
            .IsEqualTo("urn:kungfood:problem:proposal-days-invalid");
    }

    [Test]
    public async Task A_proposal_for_a_week_that_is_not_a_monday_is_a_week_invalid_400_and_over_a_hundred_to_leave_out_is_a_400()
    {
        using var site = Site();

        var tuesday = await Plans(site)
            .Propose(
                Household,
                Tuesday,
                Body<WeekProposalRequest>("""{"days":["2026-12-16"],"today":"2026-12-15"}"""),
                CancellationToken.None
            );
        var without = string.Join(
            ",",
            Enumerable.Range(0, 101).Select(_ => $"\"{Guid.NewGuid()}\"")
        );
        var many = await Propose(
            site,
            $$"""{"days":["2026-12-16"],"today":"2026-12-15","without":[{{without}}]}"""
        );

        await Assert.That(ProblemOf(tuesday).Type).IsEqualTo("urn:kungfood:problem:week-invalid");
        await Assert.That(StatusOf(many)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(many).Type)
            .IsEqualTo("urn:kungfood:problem:proposal-without-too-long");
    }

    [Test]
    public async Task Accepting_picks_adds_recipe_meals_at_the_end_of_their_days_and_answers_the_week()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");
        var bean = await MakeRecipe(site, "Bean stew");
        await Add(site, """{"day":"2026-12-16","kind":"EatingOut"}""");

        var accepted = await Accept(
            site,
            $$"""{"picks":[{"day":"2026-12-16","recipeId":"{{apple}}"},{"day":"2026-12-17","recipeId":"{{bean}}"}]}"""
        );

        var meals = ValueOf(accepted).Meals;
        await Assert.That(StatusOf(accepted)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(meals.Select(m => (m.Day.Day, m.Position, m.Title)))
            .IsEquivalentTo([(16, 0, (string?)null), (16, 1, "Apple pie"), (17, 0, "Bean stew")]);
        await Assert
            .That(meals.Where(m => m.Title is not null).Select(m => (m.Scale, m.Everyone, m.Note)))
            .IsEquivalentTo([
                (new Fraction(1, 1), true, (string?)null),
                (new Fraction(1, 1), true, (string?)null),
            ]);
    }

    [Test]
    public async Task Accepting_refuses_an_unknown_recipe_with_a_404_and_adds_none()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");

        var accepted = await Accept(
            site,
            $$"""{"picks":[{"day":"2026-12-16","recipeId":"{{apple}}"},{"day":"2026-12-17","recipeId":"{{Guid.NewGuid()}}"}]}"""
        );

        await Assert.That(StatusOf(accepted)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(accepted).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-recipe");
        await Assert
            .That(ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None)).Meals)
            .IsEmpty();
    }

    [Test]
    public async Task Accepting_refuses_no_picks_and_a_recipe_twice_with_a_400_and_a_day_outside_the_week_as_a_place_problem()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");

        var none = await Accept(site, """{"picks":[]}""");
        var twice = await Accept(
            site,
            $$"""{"picks":[{"day":"2026-12-16","recipeId":"{{apple}}"},{"day":"2026-12-17","recipeId":"{{apple}}"}]}"""
        );
        var outside = await Accept(
            site,
            $$"""{"picks":[{"day":"2026-12-21","recipeId":"{{apple}}"}]}"""
        );

        await Assert.That(StatusOf(none)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(none).Type)
            .IsEqualTo("urn:kungfood:problem:proposal-picks-invalid");
        await Assert.That(ProblemOf(none).Extensions["reason"]?.ToString()).IsEqualTo("empty");
        await Assert
            .That(ProblemOf(twice).Extensions["reason"]?.ToString())
            .IsEqualTo("recipe-repeated");
        await Assert
            .That(ProblemOf(outside).Type)
            .IsEqualTo("urn:kungfood:problem:planned-place-invalid");
    }

    [Test]
    public async Task Accepting_into_a_full_day_is_a_409_and_adds_none()
    {
        using var site = Site();
        var apple = await MakeRecipe(site, "Apple pie");
        var bean = await MakeRecipe(site, "Bean stew");
        for (var meal = 0; meal < 12; meal++)
            await Add(site, """{"day":"2026-12-17","kind":"EatingOut"}""");

        var accepted = await Accept(
            site,
            $$"""{"picks":[{"day":"2026-12-16","recipeId":"{{apple}}"},{"day":"2026-12-17","recipeId":"{{bean}}"}]}"""
        );

        await Assert.That(StatusOf(accepted)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(accepted).Type).IsEqualTo("urn:kungfood:problem:plan-day-full");
        await Assert
            .That(
                ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
                    .Meals.Count(m => m.Day == new DateOnly(2026, 12, 16))
            )
            .IsEqualTo(0);
    }

    private static Task<ActionResult<WeekProposalDetail>> Propose(
        WebApplicationFactory<Program> site,
        string body
    ) =>
        Plans(site)
            .Propose(Household, Week, Body<WeekProposalRequest>(body), CancellationToken.None);

    private static Task<ActionResult<WeekPlanDetail>> Accept(
        WebApplicationFactory<Program> site,
        string body
    ) =>
        Plans(site)
            .AcceptProposal(
                Household,
                Week,
                Body<AcceptWeekProposalRequest>(body),
                CancellationToken.None
            );

    private static Task<ActionResult<WeekPlanDetail>> Add(
        WebApplicationFactory<Program> site,
        string body
    ) => Plans(site).Add(Household, Week, Body<NewPlannedMeal>(body), CancellationToken.None);

    private static async Task<Guid> MakeRecipe(
        WebApplicationFactory<Program> site,
        string title,
        params object[] lines
    )
    {
        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(
                    JsonSerializer.Serialize(
                        new { title, ingredientGroups = new[] { new { lines } } },
                        Json
                    )
                ),
                CancellationToken.None
            );
        return ValueOf<RecipeDetail>(created).Id;
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository, InMemoryImports>();
                services.RemoveAll<IHouseholdRepository>();
                services.RemoveAll<IEaterRepository>();
                services.AddSingleton<HouseholdOfTwo>();
                services.AddSingleton<IHouseholdRepository>(sp =>
                    sp.GetRequiredService<HouseholdOfTwo>()
                );
                services.AddSingleton<IEaterRepository>(sp =>
                    sp.GetRequiredService<HouseholdOfTwo>()
                );
            })
        );

    private static DefaultHttpContext HttpOf(WebApplicationFactory<Program> site, Guid household)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household)));
        return http;
    }

    private static LiveWeekPlansController Plans(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        return new LiveWeekPlansController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site, Household);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;

    // Sam the member and Robin, an eater with no login, in the one household the spec uses; any other household has nobody.
    private sealed class HouseholdOfTwo : IHouseholdRepository, IEaterRepository
    {
        public IReadOnlyList<EaterFoodExclusion> RobinFoods { get; set; } = [];

        public Task<Household?> FindAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<Household?>(
                new Household(
                    householdId,
                    "Test",
                    householdId == WeekPlansOverTheApi.Household
                        ?
                        [
                            new Member(
                                Account,
                                "Sam",
                                KungFood.Domain.Households.HouseholdRole.Owner
                            ),
                        ]
                        : []
                )
            );

        public Task<bool> IsMemberAsync(
            Guid householdId,
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);

        public Task<IReadOnlyList<Household>> ForAccountAsync(
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<Eater>> ListAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Eater>>(
                householdId == WeekPlansOverTheApi.Household
                    ? [new Eater(Robin, "Robin", null, []) { FoodExclusions = RobinFoods }]
                    : []
            );

        public Task<Eater?> FindAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task SaveAsync(
            Guid householdId,
            Eater eater,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<bool> RemoveAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }
}
