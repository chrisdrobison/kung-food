using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

/// <summary>Barcode scanning with OpenFoodFacts:Enabled false.</summary>
public class ScanningWithOpenFoodFactsSwitchedOff
{
    [ClassDataSource<UseCaseSystemWithoutOpenFoodFacts>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystemWithoutOpenFoodFacts App { get; init; }

    [Test]
    public async Task A_barcode_nobody_confirmed_is_unknown_and_no_request_leaves_the_instance_but_a_confirmed_one_is_still_proposed()
    {
        var sam = await App.NewHouseholdAsync();
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Location("Cupboard").Id;
        var code = ScannedBarcodes.New();
        App.System.OpenFoodFacts.Knows(code, "Rice", null, "en:rice");

        var unknown = (
            await App.Send<Result<PantryBarcodeLookup>>(new LookUpPantryBarcode(sam, code))
        ).Value;
        await App.Send<Result<PantryView>>(
            new MarkPantryFoodsOnHand(sam, [new PantryPlacement(cupboard, "flour", code)])
        );
        var remembered = (
            await App.Send<Result<PantryBarcodeLookup>>(new LookUpPantryBarcode(sam, code))
        ).Value;

        await Assert.That(unknown.Source).IsEqualTo(PantryBarcodeSource.None);
        await Assert.That(unknown.Food).IsNull();
        await Assert.That(remembered.Source).IsEqualTo(PantryBarcodeSource.Household);
        await Assert.That(App.System.OpenFoodFacts.RequestsFor(code)).IsEmpty();
    }
}
