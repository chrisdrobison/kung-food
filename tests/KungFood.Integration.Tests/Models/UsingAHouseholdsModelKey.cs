using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Models;

/// <summary>Which key answers a household's AI job (issue 605). Each test's key is its own, so it picks out only its own calls.</summary>
public class UsingAHouseholdsModelKey
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [ClassDataSource<UseCaseSystemWithNoServerModel>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystemWithNoServerModel NoServerModel { get; init; }

    [Test]
    public async Task A_household_with_a_key_of_its_own_is_asked_with_it_and_one_without_is_not()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var key = await SaveKeyAsync(App, sam);
        var input = CreateInput();
        App.Models.Answer(ModelAsk.Mentioning(input), new Proposal("Pancakes"), CreateUsage());

        var mine = await AskAsync(sam, input);
        var theirs = await AskAsync(alex, input);

        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(theirs.IsSuccess).IsTrue();
        var asks = App.Models.GetAsks(ModelAsk.Mentioning(input));
        await Assert
            .That(asks[0].HouseholdKey!.Provider)
            .IsEqualTo(HouseholdModelProvider.Anthropic);
        await Assert.That(asks[0].HouseholdKey!.Secret!.Value).IsEqualTo(key);
        await Assert.That(asks[1].HouseholdKey).IsNull();
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_key_that_needs_saving_again_is_not_used_and_neither_is_the_servers()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);
        await using (var admin = await Databases.Open(App.System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "UPDATE \"HouseholdModelKeys\" SET \"Provider\" = 'Elsewhere' WHERE \"HouseholdId\" = @household",
                ("household", sam.HouseholdId)
            );
        var input = CreateInput();

        var asked = await AskAsync(sam, input);

        await AssertNotUsable(asked, HouseholdModelKeyFault.NeedsSavingAgain);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input))).IsEmpty();
    }

    [Test]
    public async Task A_key_the_provider_will_not_take_is_said_so_and_the_server_is_not_asked_instead()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveKeyAsync(App, sam);
        var input = CreateInput();
        App.Models.AnswerKeyNotUsable(
            ModelAsk.Mentioning(input),
            HouseholdModelKeyFault.OutOfCredit
        );

        var asked = await AskAsync(sam, input);

        await AssertNotUsable(asked, HouseholdModelKeyFault.OutOfCredit);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input)).Count).IsEqualTo(1);
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_with_a_key_has_a_model_on_a_server_with_none()
    {
        var (sam, alex) = await NoServerModel.CreateTwoHouseholdsAsync();
        await SaveKeyAsync(NoServerModel, sam);

        await Assert.That((await NoServerModel.GetModelUsageAsync(sam)).ModelConfigured).IsTrue();
        await Assert.That((await NoServerModel.GetModelUsageAsync(alex)).ModelConfigured).IsFalse();
    }

    [Test]
    public async Task A_scan_that_the_households_key_cannot_read_says_it_was_the_key()
    {
        var sam = await App.CreateHouseholdAsync();
        var key = await SaveKeyAsync(App, sam);
        App.Models.AnswerKeyNotUsable(
            ask => ask.HouseholdKey?.Secret?.Value == key,
            HouseholdModelKeyFault.Refused
        );

        var scan = await ImportScenes.ImportFileAsync(
            App,
            sam,
            DocumentFixtures.CreateScannedPdf(pages: 4),
            "card.pdf"
        );
        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 612, 408),
            "card.jpg"
        );

        await Assert.That(scan.Failure).IsEqualTo(ImportFailure.ModelKeyNotUsable);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.ModelKeyNotUsable);
    }

    private static async Task<string> SaveKeyAsync(UseCaseSystem app, Caller who)
    {
        var key = $"test-{Guid.NewGuid():N}";
        await app.Send<Result<SavedHouseholdModelKey>>(
            new SaveHouseholdModelKey(
                who,
                HouseholdModelProvider.Anthropic,
                new ModelKeySecret(key),
                null,
                null,
                null
            )
        );
        return key;
    }

    private static string CreateInput() => $"Mix flour {Guid.NewGuid():N}";

    private static ModelUsage CreateUsage() => new("a-model", 10, 10, new ModelPrice(1m, 1m));

    private Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, string input) =>
        App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );

    private static async Task AssertNotUsable(
        Result<ModelAnswer<Proposal>> asked,
        HouseholdModelKeyFault fault
    )
    {
        await Assert.That(asked.IsFailed).IsTrue();
        var error = asked.Errors.Single();
        await Assert.That(error).IsTypeOf<HouseholdModelKeyNotUsable>();
        await Assert.That(((HouseholdModelKeyNotUsable)error).Fault).IsEqualTo(fault);
    }
}
