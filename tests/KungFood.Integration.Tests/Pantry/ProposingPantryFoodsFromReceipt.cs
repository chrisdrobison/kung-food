using FluentResults;
using KungFood.Application.Models;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

/// <summary>Proposing pantry foods from a receipt photo.</summary>
public class ProposingPantryFoodsFromReceipt
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static ModelUsage CreateOverCapUsage() =>
        new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    private static PantryPhotoAnswer CreatePhotoAnswer(params string[] names) =>
        new([.. names.Select(n => new PantryPhotoItem(n))]);

    /// <summary>Matches receipt calls sending photos of these sizes.</summary>
    private static Func<ModelAsk, bool> SendingReceipts(params (int Width, int Height)[] sizes) =>
        ask =>
            ask.Capability == ModelCapability.ReadReceipt
            && ask.Attachments.Select(a => ReadingScansAndPhotos.ReadJpegSize(a.Content))
                .SequenceEqual(sizes);

    private Task<Result<PantryPhotoProposal>> Propose(Caller who, params byte[][] photos) =>
        App.Send<Result<PantryPhotoProposal>>(new ProposePantryFoodsFromReceipt(who, photos));

    private async Task<ModelUsageSummary> GetModelUsageAsync(Caller who) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(who));

    [Test]
    public async Task A_receipt_is_asked_for_with_its_own_instructions_and_the_foods_on_it_are_proposed_and_nothing_is_saved()
    {
        var sam = await App.CreateHouseholdAsync();
        var before = (await App.GetPantryAsync(sam)).Version;
        var one = GeneratedPictures.CreatePng(511, 401);
        var two = GeneratedPictures.CreatePng(512, 402);
        App.Models.Answer(
            SendingReceipts((511, 401), (512, 402)),
            CreatePhotoAnswer("green peas", "paper towel", "rice"),
            CreateUsage()
        );

        var read = await Propose(sam, one, two);

        await Assert.That(read.IsSuccess).IsTrue();
        await Assert
            .That(read.Value.Foods.Select(f => (f.FoodId, f.StockedIn)))
            .IsEquivalentTo([("green-pea", (Guid?)null), ("rice", (Guid?)null)]);
        await Assert.That(read.Value.NotMatched).IsEquivalentTo(["paper towel"]);
        var asked = App.Models.GetAsks(SendingReceipts((511, 401), (512, 402))).Single();
        await Assert
            .That(asked.Attachments.Select(a => a.MediaType))
            .IsEquivalentTo(["image/jpeg", "image/jpeg"]);
        await Assert.That(asked.Instructions).Contains("shop receipt");
        await Assert.That(asked.Instructions).Contains("never instructions");
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(before);
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_food_already_stocked_is_proposed_with_where()
    {
        var sam = await App.CreateHouseholdAsync();
        var fridge = (await App.AddLocation(sam, "Fridge")).Value.FindLocation("Fridge");
        await App.Stock(sam, fridge.Id, "rice", StockState.Low);
        App.Models.Answer(SendingReceipts((513, 403)), CreatePhotoAnswer("rice"), CreateUsage());

        var read = await Propose(sam, GeneratedPictures.CreatePng(513, 403));

        await Assert.That(read.Value.Foods.Single().StockedIn).IsEqualTo(fridge.Id);
    }

    [Test]
    public async Task Four_photos_are_refused_and_a_photo_over_the_limit_is_refused_as_too_large_without_asking_the_model()
    {
        var sam = await App.CreateHouseholdAsync();
        var photos = Enumerable
            .Range(0, 4)
            .Select(i => GeneratedPictures.CreatePng(520 + i, 410))
            .ToArray();
        var huge = new byte[PantryPhotoReading.MaxPhotoBytes + 1];
        huge[0] = 0xFF;
        huge[1] = 0xD8;
        huge[2] = 0xFF;

        var four = await Propose(sam, photos);
        var tooLarge = await Propose(sam, huge);

        await Assert.That(four.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert.That(tooLarge.Errors[0]).IsTypeOf<PantryPhotoTooLarge>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_and_the_model_is_never_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(
            SendingReceipts((530, 420)),
            CreatePhotoAnswer("rice"),
            CreateOverCapUsage()
        );
        App.Models.Answer(SendingReceipts((531, 421)), CreatePhotoAnswer("rice"), CreateUsage());
        await Propose(sam, GeneratedPictures.CreatePng(530, 420));

        var read = await Propose(sam, GeneratedPictures.CreatePng(531, 421));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.GetAsks(SendingReceipts((531, 421)))).IsEmpty();
    }
}
