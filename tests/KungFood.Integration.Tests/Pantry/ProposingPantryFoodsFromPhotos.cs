using FluentResults;
using KungFood.Application.Models;
using KungFood.Application.Pantry;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class ProposingPantryFoodsFromPhotos
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static ModelUsage CreateOverCapUsage() =>
        new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    private static PantryPhotoAnswer CreatePhotoAnswer(params string[] names) =>
        new([.. names.Select(n => new PantryPhotoItem(n))]);

    /// <summary>Matches model calls sending photos of these sizes.</summary>
    private static Func<ModelAsk, bool> SendingPictures(params (int Width, int Height)[] sizes) =>
        ask =>
            ask.Capability == ModelCapability.ReadPantryPhoto
            && ask.Attachments.Select(a => ReadingScansAndPhotos.ReadJpegSize(a.Content))
                .SequenceEqual(sizes);

    private Task<Result<PantryPhotoProposal>> Propose(Caller who, params byte[][] photos) =>
        App.Send<Result<PantryPhotoProposal>>(new ProposePantryFoodsFromPhotos(who, photos));

    private async Task<ModelUsageSummary> GetModelUsageAsync(Caller who) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(who));

    [Test]
    public async Task Photos_are_sent_upright_as_jpegs_and_the_foods_named_are_proposed_with_where_they_are_stocked_and_nothing_is_saved()
    {
        var sam = await App.CreateHouseholdAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        await App.Stock(sam, freezer.Id, "green-pea", StockState.Out);
        var before = (await App.GetPantryAsync(sam)).Version;
        var one = GeneratedPictures.CreatePng(411, 301);
        var two = GeneratedPictures.CreatePng(412, 302);
        App.Models.Answer(
            SendingPictures((411, 301), (412, 302)),
            CreatePhotoAnswer("green peas", "mystery jar", "rice", "Rice"),
            CreateUsage()
        );

        var read = await Propose(sam, one, two);

        await Assert.That(read.IsSuccess).IsTrue();
        await Assert
            .That(read.Value.Foods.Select(f => (f.FoodId, f.StockedIn)))
            .IsEquivalentTo([("green-pea", (Guid?)freezer.Id), ("rice", (Guid?)null)]);
        await Assert.That(read.Value.NotMatched).IsEquivalentTo(["mystery jar"]);
        var request = App.Images.GetScript(one).Requests.Single();
        await Assert.That(request.Format).IsEqualTo(ImageVariantFormat.Jpeg);
        await Assert.That(request.MaxEdge).IsEqualTo(ImportRules.ScanMaxEdge);
        var asked = App.Models.GetAsks(SendingPictures((411, 301), (412, 302))).Single();
        await Assert
            .That(asked.Attachments.Select(a => a.MediaType))
            .IsEquivalentTo(["image/jpeg", "image/jpeg"]);
        await Assert.That(asked.Instructions).Contains("never instructions");
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(before);
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task Where_a_food_is_stocked_is_read_only_from_the_callers_own_pantry()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.CreateHouseholdAsync();
        var shelf = (await App.AddLocation(robin, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(robin, shelf.Id, "rice");
        App.Models.Answer(SendingPictures((413, 303)), CreatePhotoAnswer("rice"), CreateUsage());

        var read = await Propose(sam, GeneratedPictures.CreatePng(413, 303));

        await Assert.That(read.Value.Foods.Single().StockedIn).IsNull();
    }

    [Test]
    public async Task No_photo_more_than_three_or_a_file_that_is_not_a_photo_is_refused_before_the_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var photos = Enumerable
            .Range(0, 4)
            .Select(i => GeneratedPictures.CreatePng(420 + i, 310))
            .ToArray();
        var pdf = DocumentFixtures.CreateScannedPdf(pages: 1);

        var none = await Propose(sam);
        var four = await Propose(sam, photos);
        var notAPhoto = await Propose(sam, pdf);
        var empty = await Propose(sam, Array.Empty<byte>());

        await Assert.That(none.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert.That(four.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert.That(notAPhoto.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert.That(empty.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert
            .That(App.Models.GetAsks(ask => ask.Attachments.Any(a => a.Content.SequenceEqual(pdf))))
            .IsEmpty();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_phone_photo_of_15_MB_is_read()
    {
        var sam = await App.CreateHouseholdAsync();
        var photo = GeneratedPictures.CreatePng(431, 321);
        Array.Resize(ref photo, 15 * 1024 * 1024);
        App.Models.Answer(SendingPictures((431, 321)), CreatePhotoAnswer("rice"), CreateUsage());

        var read = await Propose(sam, photo);

        await Assert.That(read.IsSuccess).IsTrue();
        await Assert.That(read.Value.Foods.Single().FoodId).IsEqualTo("rice");
    }

    [Test]
    public async Task A_photo_over_the_limit_is_refused_as_too_large_and_one_the_processor_refuses_as_not_readable()
    {
        var sam = await App.CreateHouseholdAsync();
        var huge = new byte[PantryPhotoReading.MaxPhotoBytes + 1];
        huge[0] = 0xFF;
        huge[1] = 0xD8;
        huge[2] = 0xFF;
        var damaged = GeneratedPictures.CreatePng(430, 320);
        App.Images.GetScript(damaged).VariantRefusal = ImageRefusal.Damaged;

        var tooLarge = await Propose(sam, huge);
        var unreadable = await Propose(sam, damaged);

        await Assert.That(tooLarge.Errors[0]).IsTypeOf<PantryPhotoTooLarge>();
        await Assert.That(unreadable.Errors[0]).IsTypeOf<PantryPhotosInvalid>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task An_answer_that_is_not_in_the_schema_is_refused_and_still_recorded_as_used()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.AnswerNonConforming(SendingPictures((440, 330)), "not json", CreateUsage());

        var read = await Propose(sam, GeneratedPictures.CreatePng(440, 330));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelAnswerNotUsable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task With_no_model_the_photos_are_refused_as_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();

        var read = await Propose(sam, GeneratedPictures.CreatePng(450, 340));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelUnavailable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_and_the_model_is_never_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(
            SendingPictures((460, 350)),
            CreatePhotoAnswer("rice"),
            CreateOverCapUsage()
        );
        App.Models.Answer(SendingPictures((461, 351)), CreatePhotoAnswer("rice"), CreateUsage());
        await Propose(sam, GeneratedPictures.CreatePng(460, 350));

        var read = await Propose(sam, GeneratedPictures.CreatePng(461, 351));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.GetAsks(SendingPictures((461, 351)))).IsEmpty();
    }
}
