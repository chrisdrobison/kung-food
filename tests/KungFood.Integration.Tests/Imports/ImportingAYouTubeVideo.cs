using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ImportingAYouTubeVideo
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private Video CreateVideo(string? imageUrl = null)
    {
        var id = App.Videos.CreateId();
        return new Video(
            id,
            $"Peanut Noodles {id}",
            "Example Cook",
            "200 g dried noodles\n2 tbsp lime juice",
            "today we boil the noodles until tender\nthen toss them with the lime juice",
            imageUrl
        );
    }

    private static ModelRecipeAnswer CreateNoodlesAnswer() =>
        new(
            null,
            [new(null, ["200 g dried noodles", "2 tbsp lime juice"])],
            [new(null, ["boil the noodles until tender", "toss them with the lime juice"])]
        );

    private async Task<Import> ImportAsync(Caller sam, string address)
    {
        var started = await ImportScenes.StartImportAsync(App, sam, new Uri(address));
        return await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
    }

    [Test]
    public async Task A_video_becomes_a_draft_with_its_title_channel_address_and_picture()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = new Uri($"https://images.example/{Guid.NewGuid():N}.jpg");
        var video = CreateVideo(picture.AbsoluteUri);
        App.Videos.Serve(video);
        App.Pages.ServeImage(picture, GeneratedPictures.CreatePng(1200, 800));
        App.Models.Answer(ModelAsk.Mentioning(video.Id), CreateNoodlesAnswer(), CreateUsage());
        var shared = $"https://youtu.be/{video.Id}?t=42";

        var import = await ImportAsync(sam, shared);
        await Eventually.MustHoldAsync(
            async () =>
                (await ImportScenes.ReadAsync(App, sam, import.Id)).Image?.State
                == ImportImageState.Kept,
            "the video's picture to be kept"
        );

        var draft = import.Draft!;
        await Assert.That(draft.Title).IsEqualTo(video.Title);
        await Assert.That(draft.Author).IsEqualTo("Example Cook");
        await Assert.That(draft.SourceUrl).IsEqualTo($"https://www.youtube.com/watch?v={video.Id}");
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["200 g dried noodles", "2 tbsp lime juice"]);
        await Assert.That(draft.StepGroups.Single().Steps.Count).IsEqualTo(2);
        await Assert.That(App.Pages.CountPageRequests(new Uri(shared))).IsEqualTo(0);
    }

    [Test]
    public async Task A_video_that_cannot_be_read_is_imported_from_its_page()
    {
        var sam = await App.CreateHouseholdAsync();
        var id = App.Videos.CreateId();
        var address = new Uri($"https://www.youtube.com/watch?v={id}");
        App.Pages.ServeHtml(address, ImportScenes.CreatePancakesHtml());

        var import = await ImportAsync(sam, address.AbsoluteUri);

        await Assert.That(import.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert.That(App.Videos.CountRequests(id)).IsEqualTo(1);
    }

    [Test]
    public async Task A_video_with_no_ingredients_and_no_steps_to_be_found_fails_as_nothing_readable()
    {
        var sam = await App.CreateHouseholdAsync();
        var video = CreateVideo();
        App.Videos.Serve(video);

        var import = await ImportAsync(sam, $"https://www.youtube.com/watch?v={video.Id}");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(import.Draft).IsNull();
    }

    [Test]
    public async Task An_address_that_only_looks_like_a_videos_is_never_read_as_one()
    {
        var sam = await App.CreateHouseholdAsync();
        var video = CreateVideo();
        App.Videos.Serve(video);
        var address = new Uri($"https://youtube.com.example/watch?v={video.Id}");
        App.Pages.ServeHtml(address, ImportScenes.CreatePancakesHtml());

        var import = await ImportAsync(sam, address.AbsoluteUri);

        await Assert.That(import.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert.That(App.Videos.CountRequests(video.Id)).IsEqualTo(0);
    }

    [Test]
    public async Task Retrying_with_the_model_reads_the_videos_text_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var video = CreateVideo();
        App.Videos.Serve(video);
        App.Models.Answer(ModelAsk.Mentioning(video.Id), CreateNoodlesAnswer(), CreateUsage());
        var import = await ImportAsync(sam, $"https://www.youtube.com/shorts/{video.Id}");
        App.Models.Answer(
            ModelAsk.Mentioning(video.Id),
            new ModelRecipeAnswer(
                null,
                [new(null, ["2 tbsp lime juice"])],
                [new(null, ["toss them with the lime juice"])]
            ),
            CreateUsage()
        );

        var read = await App.Send<Result>(new ReadImportWithAi(sam, import.Id));

        await Assert.That(read.IsSuccess).IsTrue();
        var draft = (await ImportScenes.ReadAsync(App, sam, import.Id)).Draft!;
        await Assert.That(draft.Title).IsEqualTo(video.Title);
        await Assert.That(draft.IngredientGroups.Single().Lines.Count).IsEqualTo(1);
        await Assert
            .That(App.Models.GetAsks(ModelAsk.Mentioning(video.Id))[^1].Input)
            .Contains(video.Transcript!);
    }
}
