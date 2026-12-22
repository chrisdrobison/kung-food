using System.Net;
using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using KungFood.StandIns;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

/// <summary>Looking up and remembering a barcode against stand-in Open Food Facts.</summary>
public class ScanningABarcodeIntoThePantry
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private StandInOpenFoodFacts OpenFoodFacts => App.System.OpenFoodFacts;

    private Task<Result<PantryBarcodeLookup>> LookUp(Caller who, string code) =>
        App.Send<Result<PantryBarcodeLookup>>(new LookUpPantryBarcode(who, code));

    private async Task<Guid> AddCupboardAsync(Caller who) =>
        (await App.AddLocation(who, "Cupboard")).Value.FindLocation("Cupboard").Id;

    private Task<Result<PantryView>> PutIn(
        Caller who,
        Guid location,
        string food,
        string? barcode
    ) =>
        App.Send<Result<PantryView>>(
            new MarkPantryFoodsOnHand(who, [new PantryPlacement(location, food, barcode)])
        );

    private void KnowsAsCannedChickpeas(string code) =>
        OpenFoodFacts.AddProduct(
            code,
            "Brand Chickpeas in water",
            null,
            "en:plant-based-foods",
            "en:legumes",
            "en:canned-chickpeas"
        );

    [Test]
    public async Task A_barcode_the_household_has_not_scanned_is_asked_of_Open_Food_Facts_and_its_food_is_proposed_with_where_it_is_stocked_and_nothing_is_stored()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        await PutIn(sam, cupboard, "chickpea", null);
        var before = (await App.GetPantryAsync(sam)).Version;
        var code = ScannedBarcodes.CreateUnused();
        KnowsAsCannedChickpeas(code);

        var found = (await LookUp(sam, code)).Value;

        await Assert.That(found.Barcode).IsEqualTo(code);
        await Assert.That(found.Source).IsEqualTo(PantryBarcodeSource.OpenFoodFacts);
        await Assert
            .That(found.Food)
            .IsEqualTo(new PantryPhotoFood("chickpea", "Chickpea", cupboard));
        await Assert.That(found.ProductName).IsEqualTo("Brand Chickpeas in water");
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(before);
        var asked = OpenFoodFacts.GetRequestsFor(code).Single();
        await Assert.That(asked.UserAgent).StartsWith("KungFood/");
        await Assert.That(asked.UserAgent).EndsWith("(https://github.com/chrisdrobison/kung-food)");
        await Assert
            .That(asked.PathAndQuery)
            .IsEqualTo(
                $"/api/v2/product/{code}?fields=product_name,product_name_en,generic_name,generic_name_en,categories_hierarchy"
            );
    }

    [Test]
    public async Task A_product_that_matches_no_food_is_proposed_by_its_cleaned_name_only()
    {
        var sam = await App.CreateHouseholdAsync();
        var code = ScannedBarcodes.CreateUnused();
        OpenFoodFacts.AddProduct(code, "Zesty <Pickle> Surprise!", null, "en:snacks");

        var found = (await LookUp(sam, code)).Value;

        await Assert.That(found.Source).IsEqualTo(PantryBarcodeSource.OpenFoodFacts);
        await Assert.That(found.Food).IsNull();
        await Assert.That(found.ProductName).IsEqualTo("Zesty Pickle Surprise");
    }

    [Test]
    public async Task A_upc_a_is_looked_up_as_its_13_digits()
    {
        var sam = await App.CreateHouseholdAsync();
        OpenFoodFacts.AddProduct("0036000291452", "Tissues", null, "en:household");

        var found = (await LookUp(sam, "036000291452")).Value;

        await Assert.That(found.Barcode).IsEqualTo("0036000291452");
        await Assert.That(OpenFoodFacts.GetRequestsFor("0036000291452")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_food_confirmed_with_its_barcode_is_proposed_to_anyone_in_the_household_without_asking_Open_Food_Facts()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        var code = ScannedBarcodes.CreateUnused();
        KnowsAsCannedChickpeas(code);

        var stocked = await PutIn(sam, cupboard, "rice", code);
        var again = (await LookUp(sam, code)).Value;

        await Assert.That(stocked.IsSuccess).IsTrue();
        await Assert.That(again.Source).IsEqualTo(PantryBarcodeSource.Household);
        await Assert.That(again.Food).IsEqualTo(new PantryPhotoFood("rice", "Rice", cupboard));
        await Assert.That(again.ProductName).IsNull();
        await Assert.That(OpenFoodFacts.GetRequestsFor(code)).IsEmpty();
    }

    [Test]
    public async Task A_later_confirm_with_another_food_replaces_what_is_remembered()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        var code = ScannedBarcodes.CreateUnused();

        await PutIn(sam, cupboard, "rice", code);
        await PutIn(sam, cupboard, "flour", code);

        await Assert.That((await LookUp(sam, code)).Value.Food!.FoodId).IsEqualTo("flour");
    }

    [Test]
    public async Task A_barcode_is_remembered_when_the_food_was_already_in_the_pantry_and_the_pantry_stays_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        var stocked = await PutIn(sam, cupboard, "rice", null);
        var notices = App.Notices.GetNoticesSentTo(sam.HouseholdId).Count;
        var code = ScannedBarcodes.CreateUnused();

        var again = await PutIn(sam, cupboard, "rice", code);

        await Assert.That(again.Value.Version).IsEqualTo(stocked.Value.Version);
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count).IsEqualTo(notices);
        await Assert
            .That((await LookUp(sam, code)).Value.Source)
            .IsEqualTo(PantryBarcodeSource.Household);
    }

    [Test]
    public async Task A_barcode_one_household_remembered_is_not_proposed_to_another()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var cupboard = await AddCupboardAsync(sam);
        var code = ScannedBarcodes.CreateUnused();
        KnowsAsCannedChickpeas(code);
        await PutIn(sam, cupboard, "rice", code);

        var theirs = (await LookUp(alex, code)).Value;

        await Assert.That(theirs.Source).IsEqualTo(PantryBarcodeSource.OpenFoodFacts);
        await Assert.That(theirs.Food!.FoodId).IsEqualTo("chickpea");
        await Assert.That(OpenFoodFacts.GetRequestsFor(code)).Count().IsEqualTo(1);
    }

    [Test]
    public async Task An_invalid_barcode_on_an_entry_refuses_the_whole_command_and_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        var before = (await App.GetPantryAsync(sam)).Version;

        var refused = await App.Send<Result<PantryView>>(
            new MarkPantryFoodsOnHand(
                sam,
                [
                    new PantryPlacement(cupboard, "rice", ScannedBarcodes.CreateUnused()),
                    new PantryPlacement(cupboard, "flour", "12345"),
                ]
            )
        );

        await Assert.That(refused.HasError<PantryBarcodeInvalid>()).IsTrue();
        var pantry = await App.GetPantryAsync(sam);
        await Assert.That(pantry.Version).IsEqualTo(before);
        await Assert.That(pantry.FindLocation("Cupboard").Stock).IsEmpty();
    }

    [Test]
    public async Task A_command_that_is_refused_for_another_reason_remembers_no_barcode()
    {
        var sam = await App.CreateHouseholdAsync();
        await AddCupboardAsync(sam);
        var code = ScannedBarcodes.CreateUnused();

        var refused = await PutIn(sam, Guid.NewGuid(), "rice", code);

        await Assert.That(refused.IsFailed).IsTrue();
        await Assert
            .That((await LookUp(sam, code)).Value.Source)
            .IsNotEqualTo(PantryBarcodeSource.Household);
    }

    [Test]
    public async Task A_barcode_that_is_not_one_is_refused_before_anyone_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();

        var tooShort = await LookUp(sam, "12345");
        var wrongCheck = await LookUp(sam, "5000157024672");

        await Assert.That(tooShort.HasError<PantryBarcodeInvalid>()).IsTrue();
        await Assert.That(wrongCheck.HasError<PantryBarcodeInvalid>()).IsTrue();
        await Assert.That(OpenFoodFacts.GetRequestsFor("5000157024672")).IsEmpty();
    }

    [Test]
    public async Task A_product_Open_Food_Facts_does_not_know_is_no_food_and_source_none()
    {
        var sam = await App.CreateHouseholdAsync();
        var missing = ScannedBarcodes.CreateUnused();
        var zero = ScannedBarcodes.CreateUnused();
        OpenFoodFacts.AnswerNotFound(missing);
        OpenFoodFacts.AnswerStatusZero(zero);

        var first = (await LookUp(sam, missing)).Value;
        var second = (await LookUp(sam, zero)).Value;

        await Assert.That(first.Source).IsEqualTo(PantryBarcodeSource.None);
        await Assert.That(first.Food).IsNull();
        await Assert.That(first.ProductName).IsNull();
        await Assert.That(second.Source).IsEqualTo(PantryBarcodeSource.None);
        await Assert.That(second.Food).IsNull();
    }

    [Test]
    public async Task An_error_an_unreadable_answer_or_a_timeout_is_unavailable_and_nothing_is_remembered()
    {
        var sam = await App.CreateHouseholdAsync();
        var failing = ScannedBarcodes.CreateUnused();
        var garbled = ScannedBarcodes.CreateUnused();
        var slow = ScannedBarcodes.CreateUnused();
        OpenFoodFacts.FailBarcode(failing);
        OpenFoodFacts.AnswerUnreadably(garbled);
        OpenFoodFacts.DelayAnswer(slow, TimeSpan.FromSeconds(8));

        var results = new[]
        {
            await LookUp(sam, failing),
            await LookUp(sam, garbled),
            await LookUp(sam, slow),
        };

        await Assert.That(results.All(r => r.HasError<BarcodeLookupUnavailable>())).IsTrue();
    }

    [Test]
    public async Task Unavailable_still_lets_the_member_confirm_a_food_chosen_by_hand_for_the_barcode()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = await AddCupboardAsync(sam);
        var code = ScannedBarcodes.CreateUnused();
        OpenFoodFacts.FailBarcode(code, HttpStatusCode.BadGateway);
        await Assert.That((await LookUp(sam, code)).HasError<BarcodeLookupUnavailable>()).IsTrue();

        await PutIn(sam, cupboard, "flour", code);

        await Assert.That((await LookUp(sam, code)).Value.Food!.FoodId).IsEqualTo("flour");
    }
}
