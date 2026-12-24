using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Models;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The pantry endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the pantry does
/// is tested on Postgres, in KungFood.Integration.Tests/Pantry.
/// </summary>
public class PantryOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid LocationId = Guid.NewGuid();
    private static readonly Guid StockId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly string Root = $"/api/households/{Household}/pantry";

    private static readonly PantryView Listed = new(
        [
            new PantryLocationView(
                LocationId,
                "Freezer",
                [
                    new PantryStockView(
                        new PantryStock(
                            StockId,
                            "green-pea",
                            StockState.Low,
                            null,
                            new DateOnly(2026, 12, 18)
                        ),
                        "Green pea"
                    ),
                ]
            ),
            new PantryLocationView(
                Guid.NewGuid(),
                "Cupboard",
                [
                    new PantryStockView(
                        new PantryStock(
                            Guid.NewGuid(),
                            "flour",
                            StockState.Have,
                            Quantity.Exact(new Rational(3, 2), Unit.Kilogram)
                        ),
                        "Flour"
                    ),
                ]
            ),
        ],
        4
    );

    private static readonly PantryPhotoProposal Proposed = new(
        [new PantryPhotoFood("green-pea", "Green pea", LocationId), new("rice", "Rice", null)],
        ["mystery jar"]
    );

    private static readonly PantryBarcodeLookup Scanned = new(
        "5000157024671",
        PantryBarcodeSource.OpenFoodFacts,
        new PantryPhotoFood("rice", "Rice", LocationId),
        "Basmati rice"
    );

    [Test]
    public async Task The_pantry_is_a_200_of_locations_with_their_stock_states_and_exact_amounts()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPantry>(q => q.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var pantry = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(pantry.GetProperty("version").GetInt64()).IsEqualTo(4);
        var freezer = pantry.GetProperty("locations")[0];
        await Assert.That(freezer.GetProperty("id").GetGuid()).IsEqualTo(LocationId);
        await Assert.That(freezer.GetProperty("name").GetString()).IsEqualTo("Freezer");
        await Assert
            .That(freezer.GetProperty("stock")[0].GetRawText())
            .IsEqualTo(
                $$"""{"id":"{{StockId}}","name":"Green pea","state":"Low","foodId":"green-pea","useBy":"2026-12-18"}"""
            );
        await Assert
            .That(
                pantry
                    .GetProperty("locations")[1]
                    .GetProperty("stock")[0]
                    .GetProperty("amount")
                    .GetRawText()
            )
            .IsEqualTo("""{"quantity":{"numerator":3,"denominator":2},"unit":"kg"}""");
    }

    [Test]
    public async Task The_fits_of_the_recipes_are_a_200_of_whether_stocked_and_each_recipes_missing_foods()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipePantryFits>(q =>
                q.Caller.HouseholdId == Household && q.Today == Today
            )
            .RespondWith(
                Result.Ok(
                    new PantryRecipeFits(
                        true,
                        [
                            new RecipeShortfall(
                                RecipeId,
                                ["Leek"],
                                ["Buttermilk"],
                                2,
                                [new FoodDueSoon("Yogurt", Today.AddDays(2))]
                            ),
                        ]
                    )
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/recipes?today=2026-12-16");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"stocked":true,"recipes":[{"recipeId":"{{RecipeId}}","missing":["Leek"],"substituted":["Buttermilk"],"unrecognised":2,"useSoon":[{"name":"Yogurt","useBy":"2026-12-18"}]}]}"""
            );
    }

    [Test]
    public async Task The_fit_of_a_recipe_is_a_200_with_the_fit_of_each_line_by_name()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var line = Guid.NewGuid();
        var sub = Guid.NewGuid();
        var low = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetRecipePantryFit>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId && q.Today == Today
            )
            .RespondWith(
                Result.Ok(
                    new RecipePantryFit(
                        true,
                        ["Leek"],
                        ["Buttermilk"],
                        0,
                        [
                            new(line, LineFit.ToBuy, null, ["Trout", "Mackerel"]),
                            new(low, LineFit.OnHand, null, [], true),
                            new(sub, LineFit.Substitute, "Use kefir.", []),
                        ],
                        [new FoodDueSoon("Leek", Today)]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/recipes/{RecipeId}?today=2026-12-16");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"stocked":true,"missing":["Leek"],"substituted":["Buttermilk"],"unrecognised":0,"lines":[{"lineId":"{{line}}","fit":"ToBuy","substitute":null,"similar":["Trout","Mackerel"],"low":false},{"lineId":"{{low}}","fit":"OnHand","substitute":null,"similar":[],"low":true},{"lineId":"{{sub}}","fit":"Substitute","substitute":"Use kefir.","similar":[],"low":false}],"useSoon":[{"name":"Leek","useBy":"2026-12-16"}]}"""
            );
    }

    [Test]
    [Arguments("")]
    [Arguments("?today=")]
    [Arguments("?today=tomorrow")]
    public async Task The_fits_without_a_date_for_today_are_a_400_problem_for_each_endpoint(
        string query
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var all = await site.CreateClient(Sam).GetAsync($"{Root}/recipes{query}");
        var one = await site.CreateClient(Sam).GetAsync($"{Root}/recipes/{RecipeId}{query}");

        await Assert.That(all.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(one.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(all.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
    }

    [Test]
    public async Task The_fit_of_a_recipe_the_household_lacks_is_a_404_no_such_recipe()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetRecipePantryFit>(q => q.RecipeId == RecipeId)
            .RespondWith(Result.Fail<RecipePantryFit>(new NoSuchRecipe()));

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/recipes/{RecipeId}?today=2026-12-16");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-recipe");
    }

    [Test]
    public async Task The_recipes_using_a_stock_are_a_200_and_an_unknown_stock_is_a_404()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var unknown = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListRecipesUsingPantryStock>(q =>
                q.Caller.HouseholdId == Household && q.StockId == StockId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<PantryStockRecipe>>([
                    new PantryStockRecipe(
                        new RecipeListing(
                            RecipeId,
                            "Leek soup",
                            DateTimeOffset.UnixEpoch,
                            PrepMinutes: 10,
                            CookMinutes: 35
                        ),
                        new RecipeShortfall(RecipeId, ["Carrot"], ["Milk"], 1, [])
                    ),
                ])
            );
        site.Bus.WhenInvokedMessageOf<ListRecipesUsingPantryStock>(q => q.StockId == unknown)
            .RespondWith(Result.Fail<IReadOnlyList<PantryStockRecipe>>(new NoSuchPantryStock()));
        var client = site.CreateClient(Sam);

        var found = await client.GetAsync($"{Root}/stock/{StockId}/recipes");
        var missing = await client.GetAsync($"{Root}/stock/{unknown}/recipes");

        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await found.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"recipes":[{"id":"{{RecipeId}}","title":"Leek soup","photo":null,"totalMinutes":45,"missing":["Carrot"],"substituted":["Milk"],"unrecognised":1}]}"""
            );
        await Assert.That(missing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await missing.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-pantry-stock");
    }

    [Test]
    public async Task What_a_recipe_might_leave_is_a_200_of_rows_with_before_after_used_and_estimate()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetRecipePantryUse>(q =>
                q.Caller.HouseholdId == Household
                && q.RecipeId == RecipeId
                && q.ScaleNumerator == 3
                && q.ScaleDenominator == 2
            )
            .RespondWith(
                Result.Ok(
                    new PantryUseProposal([
                        new PantryUseRow(
                            StockId,
                            "Flour",
                            "Cupboard",
                            new PantryStockValues(
                                StockState.Have,
                                Quantity.Exact(1, Unit.Kilogram),
                                new DateOnly(2026, 12, 18)
                            ),
                            new PantryStockValues(
                                StockState.Have,
                                Quantity.Exact(new Rational(7, 8), Unit.Kilogram),
                                new DateOnly(2026, 12, 18)
                            ),
                            Quantity.Exact(new Rational(1, 8), Unit.Kilogram),
                            true
                        ),
                        new PantryUseRow(
                            Guid.NewGuid(),
                            "Eggs",
                            "Fridge",
                            new PantryStockValues(StockState.Low, null, null),
                            new PantryStockValues(StockState.Out, null, null),
                            null,
                            false
                        ),
                    ])
                )
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/recipes/{RecipeId}/use?scaleNumerator=3&scaleDenominator=2");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows");
        await Assert
            .That(rows[0].GetRawText())
            .IsEqualTo(
                $$$"""{"stockId":"{{{StockId}}}","name":"Flour","locationName":"Cupboard","before":{"state":"Have","amount":{"quantity":{"numerator":1,"denominator":1},"unit":"kg"},"useBy":"2026-12-18"},"after":{"state":"Have","amount":{"quantity":{"numerator":7,"denominator":8},"unit":"kg"},"useBy":"2026-12-18"},"estimate":true,"used":{"quantity":{"numerator":1,"denominator":8},"unit":"kg"}}"""
            );
        await Assert
            .That(rows[1].GetProperty("after").GetRawText())
            .IsEqualTo("""{"state":"Out"}""");
        await Assert.That(rows[1].TryGetProperty("used", out _)).IsFalse();
    }

    [Test]
    public async Task A_used_fraction_too_large_for_an_amount_is_shown_to_the_nearest_thousandth()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var huge = new Rational(1, System.Numerics.BigInteger.Pow(10, 30) + 1);
        site.Bus.WhenInvokedMessageOf<GetRecipePantryUse>()
            .RespondWith(
                Result.Ok(
                    new PantryUseProposal([
                        new PantryUseRow(
                            StockId,
                            "Flour",
                            "Cupboard",
                            new PantryStockValues(StockState.Have, Quantity.Exact(1), null),
                            new PantryStockValues(StockState.Have, Quantity.Exact(1), null),
                            Quantity.Exact(huge + new Rational(1, 2)),
                            false
                        ),
                    ])
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/recipes/{RecipeId}/use");

        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows");
        await Assert
            .That(rows[0].GetProperty("used").GetRawText())
            .IsEqualTo("""{"quantity":{"numerator":1,"denominator":2}}""");
    }

    [Test]
    public async Task Setting_several_stocks_sends_each_entry_with_its_state_amount_and_day_and_answers_the_pantry()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetPantryStocks>(c =>
                c.Caller.HouseholdId == Household
                && c.Entries.Count == 2
                && c.Entries[0]
                    is {
                        StockId: var first,
                        State: StockState.Low,
                        AmountNumerator: 8,
                        AmountDenominator: 1,
                        AmountUnit: "kg",
                        UseBy: { } day,
                    }
                && first == StockId
                && day == new DateOnly(2026, 12, 18)
                && c.Entries[1]
                    is {
                        State: StockState.Out,
                        AmountNumerator: null,
                        AmountUnit: null,
                        UseBy: null
                    }
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/stock",
                new
                {
                    entries = new object[]
                    {
                        new
                        {
                            stockId = StockId,
                            state = "Low",
                            amount = new
                            {
                                quantity = new { numerator = 8, denominator = 1 },
                                unit = "kg",
                            },
                            useBy = "2026-12-18",
                        },
                        new { stockId = Guid.NewGuid(), state = "Out" },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var pantry = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(pantry.GetProperty("version").GetInt64()).IsEqualTo(4);
    }

    [Test]
    public async Task Photos_sent_as_files_reach_the_command_in_order_and_the_proposal_is_a_200_of_foods_and_names_not_matched()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposePantryFoodsFromPhotos>(c =>
                c.Caller.HouseholdId == Household
                && c.Photos.Count == 2
                && c.Photos[0].SequenceEqual(new byte[] { 1, 2 })
                && c.Photos[1].SequenceEqual(new byte[] { 3 })
            )
            .RespondWith(Result.Ok(Proposed));

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Root}/photos", BuildUploadContent([1, 2], [3]));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"foods":[{"foodId":"green-pea","name":"Green pea","stockedIn":"{{LocationId}}"},{"foodId":"rice","name":"Rice","stockedIn":null}],"notMatched":["mystery jar"]}"""
            );
    }

    [Test]
    public async Task Receipt_photos_sent_as_files_reach_the_receipt_command_and_the_proposal_is_the_photo_answer()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ProposePantryFoodsFromReceipt>(c =>
                c.Caller.HouseholdId == Household
                && c.Photos.Count == 2
                && c.Photos[0].SequenceEqual(new byte[] { 1, 2 })
                && c.Photos[1].SequenceEqual(new byte[] { 3 })
            )
            .RespondWith(Result.Ok(Proposed));

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Root}/receipts", BuildUploadContent([1, 2], [3]));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"foods":[{"foodId":"green-pea","name":"Green pea","stockedIn":"{{LocationId}}"},{"foodId":"rice","name":"Rice","stockedIn":null}],"notMatched":["mystery jar"]}"""
            );
    }

    [Test]
    public async Task A_barcode_is_a_get_of_its_digits_and_the_answer_is_a_200_of_its_source_food_and_product_name()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<LookUpPantryBarcode>(q =>
                q.Caller.HouseholdId == Household && q.Barcode == "5000157024671"
            )
            .RespondWith(Result.Ok(Scanned));
        site.Bus.WhenInvokedMessageOf<LookUpPantryBarcode>(q => q.Barcode == "96385074")
            .RespondWith(
                Result.Ok(new PantryBarcodeLookup("96385074", PantryBarcodeSource.None, null, null))
            );

        var found = await site.CreateClient(Sam).GetAsync($"{Root}/barcodes/5000157024671");
        var unknown = await site.CreateClient(Sam).GetAsync($"{Root}/barcodes/96385074");

        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await found.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"barcode":"5000157024671","source":"openFoodFacts","food":{"foodId":"rice","name":"Rice","stockedIn":"{{LocationId}}"},"productName":"Basmati rice"}"""
            );
        await Assert
            .That(await unknown.Content.ReadAsStringAsync())
            .IsEqualTo("""{"barcode":"96385074","source":"none","food":null,"productName":null}""");
    }

    [Test]
    public async Task A_barcode_on_a_stocked_entry_reaches_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<MarkPantryFoodsOnHand>(c =>
                c.Entries.SequenceEqual(
                    new[] { new PantryPlacement(LocationId, "rice", "5000157024671") }
                )
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/stock",
                new
                {
                    entries = new[]
                    {
                        new
                        {
                            foodId = "rice",
                            locationId = LocationId,
                            barcode = "5000157024671",
                        },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Asking_for_substitutes_is_a_post_of_the_recipe_and_the_answer_is_a_200_of_suggestions_by_line()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var lineId = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<SuggestRecipeSubstitutes>(c =>
                c.Caller.HouseholdId == Household && c.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<SubstituteSuggestion>>([
                    new(lineId, ["Yogurt", "Milk"], "The sauce will be sharper."),
                    new(Guid.Empty, ["Rice"], null),
                ])
            );

        var response = await site.CreateClient(Sam)
            .PostAsync($"{Root}/recipes/{RecipeId}/suggestions", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"suggestions":[{"lineId":"{{lineId}}","foods":["Yogurt","Milk"],"sentence":"The sauce will be sharper."},{"lineId":"00000000-0000-0000-0000-000000000000","foods":["Rice"],"sentence":null}]}"""
            );
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_a_413_before_it_is_read()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsync(
                $"{Root}/photos",
                BuildUploadContent(new byte[3 * PantryPhotoReading.MaxPhotoBytes + 2 * 64 * 1024])
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.RequestEntityTooLarge);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:pantry-photo-too-large");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_pantry_nobody_used_reads_as_an_empty_200()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetPantry>().RespondWith(Result.Ok(new PantryView([], 0)));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"locations":[],"version":0}""");
    }

    [Test]
    public async Task Adding_a_location_sends_its_name_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddPantryLocation>(c =>
                c.Caller.HouseholdId == Household && c.Name == "Freezer"
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/locations", new { name = "Freezer" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Renaming_a_location_sends_its_id_and_name_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RenamePantryLocation>(c =>
                c.LocationId == LocationId && c.Name == "Deep freeze"
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/locations/{LocationId}", new { name = "Deep freeze" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Putting_the_locations_in_order_sends_the_ids_on_and_no_ids_as_none()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var other = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ReorderPantryLocations>(c =>
                c.LocationIds.SequenceEqual(new[] { other, LocationId })
            )
            .RespondWith(Result.Ok(Listed));
        site.Bus.WhenInvokedMessageOf<ReorderPantryLocations>(c => c.LocationIds.Count == 0)
            .RespondWith(Result.Fail<PantryView>(new PantryOrderInvalid()));

        var sent = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/locations/order",
                new { locationIds = new[] { other, LocationId } }
            );
        var none = await site.CreateClient(Sam).PutAsJsonAsync($"{Root}/locations/order", new { });

        await Assert.That(sent.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(none.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Stocking_a_food_sends_the_food_state_and_exact_amount_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<StockPantryFood>(c =>
                c.Caller.HouseholdId == Household
                && c.LocationId == LocationId
                && c.FoodId == "flour"
                && c.State == StockState.Low
                && c.AmountNumerator == 3
                && c.AmountDenominator == 2
                && c.AmountUnit == "kg"
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/locations/{LocationId}/stock",
                new
                {
                    foodId = "flour",
                    state = "Low",
                    amount = new { quantity = new { numerator = 3, denominator = 2 }, unit = "kg" },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Stocking_by_name_sends_the_name_on_and_an_own_item_is_answered_without_a_food_id()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var own = new PantryView(
            [
                new PantryLocationView(
                    LocationId,
                    "Cupboard",
                    [
                        new PantryStockView(
                            new PantryStock(
                                StockId,
                                null,
                                StockState.Have,
                                null,
                                OwnName: "Chili crisp"
                            ),
                            "Chili crisp"
                        ),
                    ]
                ),
            ],
            5
        );
        site.Bus.WhenInvokedMessageOf<StockPantryFood>(c =>
                c.FoodId is null && c.Name == "Chili crisp"
            )
            .RespondWith(Result.Ok(own));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/locations/{LocationId}/stock",
                new { name = "Chili crisp", state = "Have" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var pantry = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(pantry.GetProperty("locations")[0].GetProperty("stock")[0].GetRawText())
            .IsEqualTo($$"""{"id":"{{StockId}}","name":"Chili crisp","state":"Have"}""");
    }

    [Test]
    public async Task Stocking_an_own_item_with_others_sends_its_name_and_location_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<MarkPantryFoodsOnHand>(c =>
                c.Entries.SequenceEqual(
                    new[] { new PantryPlacement(LocationId, null, Name: "Dog food") }
                )
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/stock",
                new { entries = new[] { new { name = "Dog food", locationId = LocationId } } }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Linking_an_own_item_sends_the_stock_and_the_food_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<LinkPantryStock>(c =>
                c.Caller.HouseholdId == Household && c.StockId == StockId && c.FoodId == "green-pea"
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/food", new { foodId = "green-pea" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Stocking_foods_sends_each_food_and_location_on_and_no_entries_as_none()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<MarkPantryFoodsOnHand>(c =>
                c.Caller.HouseholdId == Household
                && c.Entries.SequenceEqual(new[] { new PantryPlacement(LocationId, "rice") })
            )
            .RespondWith(Result.Ok(Listed));
        site.Bus.WhenInvokedMessageOf<MarkPantryFoodsOnHand>(c => c.Entries.Count == 0)
            .RespondWith(Result.Fail<PantryView>(new PantryEntriesInvalid()));

        var sent = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/stock",
                new { entries = new[] { new { foodId = "rice", locationId = LocationId } } }
            );
        var none = await site.CreateClient(Sam).PostAsJsonAsync($"{Root}/stock", new { });

        await Assert.That(sent.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(none.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_stock_without_a_state_is_refused_as_a_malformed_request_before_the_pantry_is_asked()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/locations/{LocationId}/stock", new { foodId = "flour" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Setting_the_state_sends_it_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetPantryStockState>(c =>
                c.StockId == StockId && c.State == StockState.Out
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/state", new { state = "Out" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Moving_a_stock_sends_it_and_the_location_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var fridge = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<MovePantryStock>(c =>
                c.StockId == StockId && c.LocationId == fridge
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/location", new { locationId = fridge });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Setting_or_clearing_the_amount_sends_it_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetPantryStockAmount>(c =>
                c.AmountNumerator == 12 && c.AmountDenominator == 1 && c.AmountUnit is null
            )
            .RespondWith(Result.Ok(Listed));
        site.Bus.WhenInvokedMessageOf<SetPantryStockAmount>(c =>
                c.AmountNumerator is null && c.AmountUnit is null
            )
            .RespondWith(Result.Ok(Listed));

        var set = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/stock/{StockId}/amount",
                new { amount = new { quantity = new { numerator = 12, denominator = 1 } } }
            );
        var cleared = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/amount", new { });

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Setting_or_clearing_the_use_by_date_sends_the_day_or_none_on()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetPantryStockUseBy>(c =>
                c.StockId == StockId && c.UseBy == new DateOnly(2026, 12, 18)
            )
            .RespondWith(Result.Ok(Listed));
        site.Bus.WhenInvokedMessageOf<SetPantryStockUseBy>(c => c.UseBy is null)
            .RespondWith(Result.Ok(Listed));

        var set = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/use-by", new { useBy = "2026-12-18" });
        var cleared = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/stock/{StockId}/use-by", new { useBy = (string?)null });

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("RemoveLocation")]
    [Arguments("RemoveStock")]
    public async Task Removing_is_a_200_of_the_pantry_as_it_is_now(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, null);

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("version")
                    .GetInt64()
            )
            .IsEqualTo(4);
    }

    [Test]
    [Arguments("AddLocation", "pantry-name-invalid", 400, "missing")]
    [Arguments("AddLocation", "pantry-name-invalid", 400, "too-long")]
    [Arguments("AddLocation", "pantry-name-taken", 409, null)]
    [Arguments("RenameLocation", "no-such-pantry-location", 404, null)]
    [Arguments("ReorderLocations", "pantry-order-invalid", 400, null)]
    [Arguments("RemoveLocation", "no-such-pantry-location", 404, null)]
    [Arguments("StockFood", "pantry-food-unknown", 400, null)]
    [Arguments("StockFood", "pantry-food-already-stocked", 409, null)]
    [Arguments("StockFood", "pantry-amount-invalid", 400, null)]
    [Arguments("StockFood", "no-such-pantry-location", 404, null)]
    [Arguments("StockFood", "pantry-item-name-invalid", 400, null)]
    [Arguments("StockFoods", "pantry-item-name-invalid", 400, null)]
    [Arguments("LinkStock", "pantry-food-unknown", 400, null)]
    [Arguments("LinkStock", "pantry-food-already-stocked", 409, null)]
    [Arguments("LinkStock", "no-such-pantry-stock", 404, null)]
    [Arguments("StockFoods", "pantry-entries-invalid", 400, null)]
    [Arguments("StockFoods", "pantry-food-unknown", 400, null)]
    [Arguments("StockFoods", "no-such-pantry-location", 404, null)]
    [Arguments("SetState", "no-such-pantry-stock", 404, null)]
    [Arguments("SetAmount", "pantry-amount-invalid", 400, null)]
    [Arguments("SetAmount", "no-such-pantry-stock", 404, null)]
    [Arguments("SetUseBy", "pantry-use-by-invalid", 400, null)]
    [Arguments("SetUseBy", "no-such-pantry-stock", 404, null)]
    [Arguments("MoveStock", "no-such-pantry-stock", 404, null)]
    [Arguments("MoveStock", "no-such-pantry-location", 404, null)]
    [Arguments("MoveStock", "pantry-food-already-stocked", 409, null)]
    [Arguments("RemoveStock", "no-such-pantry-stock", 404, null)]
    [Arguments("RecipeUse", "cook-log-scale-invalid", 400, null)]
    [Arguments("RecipeUse", "no-such-recipe", 404, null)]
    [Arguments("SetStocks", "pantry-entries-invalid", 400, null)]
    [Arguments("SetStocks", "pantry-amount-invalid", 400, null)]
    [Arguments("SetStocks", "pantry-use-by-invalid", 400, null)]
    [Arguments("SetStocks", "no-such-pantry-stock", 404, null)]
    [Arguments("Barcode", "pantry-barcode-invalid", 400, null)]
    [Arguments("Barcode", "barcode-lookup-unavailable", 503, null)]
    [Arguments("StockFoods", "pantry-barcode-invalid", 400, null)]
    [Arguments("Photos", "pantry-photos-invalid", 400, null)]
    [Arguments("Photos", "pantry-photo-too-large", 413, null)]
    [Arguments("Photos", "model-budget-spent", 429, null)]
    [Arguments("Photos", "model-ceiling-reached", 429, null)]
    [Arguments("Photos", "model-answer-not-usable", 502, null)]
    [Arguments("Photos", "model-unavailable", 503, null)]
    [Arguments("Suggestions", "no-such-recipe", 404, null)]
    [Arguments("Suggestions", "model-budget-spent", 429, null)]
    [Arguments("Suggestions", "model-answer-not-usable", 502, null)]
    [Arguments("Suggestions", "model-unavailable", 503, null)]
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

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_pantry_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_pantry_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_pantry(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "Get",
            "AddLocation",
            "ReorderLocations",
            "RenameLocation",
            "RemoveLocation",
            "StockFood",
            "StockFoods",
            "SetState",
            "SetAmount",
            "SetUseBy",
            "MoveStock",
            "LinkStock",
            "RemoveStock",
            "Photos",
            "Suggestions",
            "RecipeFits",
            "RecipeFit",
            "RecipeUse",
            "SetStocks",
            "Barcode",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "Get" => (HttpMethod.Get, Root, null),
            "RecipeFits" => (HttpMethod.Get, $"{Root}/recipes", null),
            "RecipeFit" => (HttpMethod.Get, $"{Root}/recipes/{RecipeId}", null),
            "RecipeUse" => (HttpMethod.Get, $"{Root}/recipes/{RecipeId}/use", null),
            "Suggestions" => (HttpMethod.Post, $"{Root}/recipes/{RecipeId}/suggestions", null),
            "SetStocks" => (
                HttpMethod.Put,
                $"{Root}/stock",
                new { entries = new[] { new { stockId = StockId, state = "Low" } } }
            ),
            "AddLocation" => (
                HttpMethod.Post,
                $"{Root}/locations",
                (object?)new { name = "Freezer" }
            ),
            "ReorderLocations" => (
                HttpMethod.Put,
                $"{Root}/locations/order",
                new { locationIds = new[] { LocationId } }
            ),
            "RenameLocation" => (
                HttpMethod.Put,
                $"{Root}/locations/{LocationId}",
                new { name = "Deep freeze" }
            ),
            "RemoveLocation" => (HttpMethod.Delete, $"{Root}/locations/{LocationId}", null),
            "StockFood" => (
                HttpMethod.Post,
                $"{Root}/locations/{LocationId}/stock",
                new { foodId = "flour", state = "Have" }
            ),
            "StockFoods" => (
                HttpMethod.Post,
                $"{Root}/stock",
                new { entries = new[] { new { foodId = "rice", locationId = LocationId } } }
            ),
            "LinkStock" => (
                HttpMethod.Put,
                $"{Root}/stock/{StockId}/food",
                new { foodId = "green-pea" }
            ),
            "SetState" => (HttpMethod.Put, $"{Root}/stock/{StockId}/state", new { state = "Low" }),
            "SetAmount" => (HttpMethod.Put, $"{Root}/stock/{StockId}/amount", new { }),
            "SetUseBy" => (
                HttpMethod.Put,
                $"{Root}/stock/{StockId}/use-by",
                new { useBy = "2026-12-18" }
            ),
            "MoveStock" => (
                HttpMethod.Put,
                $"{Root}/stock/{StockId}/location",
                new { locationId = LocationId }
            ),
            "RemoveStock" => (HttpMethod.Delete, $"{Root}/stock/{StockId}", null),
            "Photos" => (HttpMethod.Post, $"{Root}/photos", null),
            "Barcode" => (HttpMethod.Get, $"{Root}/barcodes/5000157024671", null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content =
                endpoint == "Photos"
                    ? BuildUploadContent([
                        [1, 2, 3],
                    ])
                : body is null ? null
                : JsonContent.Create(body),
        };
    }

    private static MultipartFormDataContent BuildUploadContent(params byte[][] photos)
    {
        var form = new MultipartFormDataContent();
        foreach (var photo in photos)
        {
            var file = new ByteArrayContent(photo);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(file, "files", "shelf.jpg");
        }
        return form;
    }

    private static void Answer(EdgeOnlySite site, string endpoint, IError? refusal)
    {
        var answer = refusal is null ? Result.Ok(Listed) : Result.Fail<PantryView>(refusal);
        switch (endpoint)
        {
            case "Photos":
                site.Bus.WhenInvokedMessageOf<ProposePantryFoodsFromPhotos>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok(Proposed)
                            : Result.Fail<PantryPhotoProposal>(refusal)
                    );
                break;
            case "Suggestions":
                site.Bus.WhenInvokedMessageOf<SuggestRecipeSubstitutes>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok<IReadOnlyList<SubstituteSuggestion>>([])
                            : Result.Fail<IReadOnlyList<SubstituteSuggestion>>(refusal)
                    );
                break;
            case "RecipeUse":
                site.Bus.WhenInvokedMessageOf<GetRecipePantryUse>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok(new PantryUseProposal([]))
                            : Result.Fail<PantryUseProposal>(refusal)
                    );
                break;
            case "Barcode":
                site.Bus.WhenInvokedMessageOf<LookUpPantryBarcode>()
                    .RespondWith(
                        refusal is null
                            ? Result.Ok(Scanned)
                            : Result.Fail<PantryBarcodeLookup>(refusal)
                    );
                break;
            case "SetStocks":
                site.Bus.WhenInvokedMessageOf<SetPantryStocks>().RespondWith(answer);
                break;
            case "AddLocation":
                site.Bus.WhenInvokedMessageOf<AddPantryLocation>().RespondWith(answer);
                break;
            case "RenameLocation":
                site.Bus.WhenInvokedMessageOf<RenamePantryLocation>().RespondWith(answer);
                break;
            case "ReorderLocations":
                site.Bus.WhenInvokedMessageOf<ReorderPantryLocations>().RespondWith(answer);
                break;
            case "RemoveLocation":
                site.Bus.WhenInvokedMessageOf<RemovePantryLocation>(c => c.LocationId == LocationId)
                    .RespondWith(answer);
                break;
            case "StockFood":
                site.Bus.WhenInvokedMessageOf<StockPantryFood>().RespondWith(answer);
                break;
            case "StockFoods":
                site.Bus.WhenInvokedMessageOf<MarkPantryFoodsOnHand>().RespondWith(answer);
                break;
            case "SetState":
                site.Bus.WhenInvokedMessageOf<SetPantryStockState>().RespondWith(answer);
                break;
            case "SetAmount":
                site.Bus.WhenInvokedMessageOf<SetPantryStockAmount>().RespondWith(answer);
                break;
            case "SetUseBy":
                site.Bus.WhenInvokedMessageOf<SetPantryStockUseBy>().RespondWith(answer);
                break;
            case "MoveStock":
                site.Bus.WhenInvokedMessageOf<MovePantryStock>().RespondWith(answer);
                break;
            case "LinkStock":
                site.Bus.WhenInvokedMessageOf<LinkPantryStock>().RespondWith(answer);
                break;
            case "RemoveStock":
                site.Bus.WhenInvokedMessageOf<RemovePantryStock>(c => c.StockId == StockId)
                    .RespondWith(answer);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? reason) =>
        slug switch
        {
            "pantry-name-invalid" => new PantryNameInvalid(
                reason == "missing" ? PantryProblem.NameMissing : PantryProblem.NameTooLong
            ),
            "pantry-name-taken" => new PantryNameTaken(),
            "no-such-pantry-location" => new NoSuchPantryLocation(),
            "no-such-pantry-stock" => new NoSuchPantryStock(),
            "pantry-food-unknown" => new PantryFoodUnknown(),
            "pantry-item-name-invalid" => new PantryItemNameInvalid(),
            "pantry-food-already-stocked" => new PantryFoodAlreadyStocked(),
            "pantry-amount-invalid" => new PantryAmountInvalid(),
            "pantry-use-by-invalid" => new PantryUseByInvalid(),
            "pantry-order-invalid" => new PantryOrderInvalid(),
            "pantry-entries-invalid" => new PantryEntriesInvalid(),
            "pantry-barcode-invalid" => new PantryBarcodeInvalid(),
            "barcode-lookup-unavailable" => new BarcodeLookupUnavailable(),
            "cook-log-scale-invalid" => new CookLogScaleInvalid(1_000_000),
            "no-such-recipe" => new NoSuchRecipe(),
            "pantry-photos-invalid" => new PantryPhotosInvalid(),
            "pantry-photo-too-large" => new PantryPhotoTooLarge(),
            "model-budget-spent" => new ModelBudgetSpent(1.5m, 1m),
            "model-ceiling-reached" => new ModelCeilingReached(21m, 20m),
            "model-answer-not-usable" => new ModelAnswerNotUsable("not json"),
            "model-unavailable" => new ModelUnavailable("no model"),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
