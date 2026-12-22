using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Models;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Setting the server-wide model spend ceiling.</summary>
[NotInParallel]
public class SettingTheModelCeiling
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Before(Test)]
    [After(Test)]
    public async Task ForgetTheSavedCeiling()
    {
        await App.ClearSavedModelCeilingAsync();
        await App.ClearSavedModelBudgetAsync();
        await App.ClearSavedStorageQuotaAsync();
    }

    [Test]
    public async Task Households_together_at_the_ceiling_are_refused_before_anything_is_sent()
    {
        App.Clock.Set(new DateTimeOffset(2037, 3, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        var ben = await App.CreateHouseholdAsync();
        await SaveAsync(admin, 50m, 5m);
        await AskAsync(ana, CreateUsageCosting(3m));
        await AskAsync(ben, CreateUsageCosting(2m));
        var input = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(input),
            new Proposal("Pancakes"),
            CreateUsageCosting(1m)
        );

        var refused = await AskAsync(ana, input);

        var error = refused.Errors.Single();
        await Assert.That(error).IsTypeOf<ModelCeilingReached>();
        await Assert.That(((ModelCeilingReached)error).SpentUsd).IsEqualTo(5m);
        await Assert.That(((ModelCeilingReached)error).CeilingUsd).IsEqualTo(5m);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(input))).IsEmpty();
        await Assert.That((await GetModelUsageAsync(ana)).ServerPaused).IsTrue();
        await Assert.That((await GetModelUsageAsync(ben)).ServerPaused).IsTrue();
    }

    [Test]
    public async Task Under_the_ceiling_a_household_is_served_and_is_not_paused()
    {
        App.Clock.Set(new DateTimeOffset(2037, 4, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        await SaveAsync(admin, 50m, 5m);
        await AskAsync(ana, CreateUsageCosting(3m));
        var input = $"Mix flour {Guid.NewGuid():N}";

        var served = await AskAsync(ana, input, CreateUsageCosting(1m));

        await Assert.That(served.IsSuccess).IsTrue();
        await Assert.That((await GetModelUsageAsync(ana)).ServerPaused).IsFalse();
    }

    [Test]
    public async Task A_ceiling_of_zero_pauses_a_household_that_has_spent_nothing()
    {
        App.Clock.Set(new DateTimeOffset(2037, 5, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        await SaveAsync(admin, 1m, 0m);

        var refused = await AskAsync(ana, CreateInput(), CreateUsageCosting(0.1m));

        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelCeilingReached>();
        await Assert.That((await GetModelUsageAsync(ana)).ServerPaused).IsTrue();
    }

    [Test]
    public async Task A_household_over_its_own_budget_is_told_so_and_not_that_the_server_is_paused()
    {
        App.Clock.Set(new DateTimeOffset(2037, 6, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        await SaveAsync(admin, 2m, 4m);
        await AskAsync(ana, CreateUsageCosting(2m));
        await SaveAsync(admin, 2m, 1m);

        var refused = await AskAsync(ana, CreateInput(), CreateUsageCosting(0.1m));

        await Assert.That(refused.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task The_next_month_starts_again_from_nothing()
    {
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        App.Clock.Set(new DateTimeOffset(2037, 7, 31, 23, 59, 59, TimeSpan.Zero));
        await SaveAsync(admin, 5m, 3m);
        await AskAsync(ana, CreateUsageCosting(3m));
        var inJuly = await AskAsync(ana, CreateInput(), CreateUsageCosting(0.1m));
        App.Clock.Set(new DateTimeOffset(2037, 8, 1, 0, 0, 0, TimeSpan.Zero));

        var inAugust = await AskAsync(ana, CreateInput(), CreateUsageCosting(0.1m));

        await Assert.That(inJuly.Errors.Single()).IsTypeOf<ModelCeilingReached>();
        await Assert.That(inAugust.IsSuccess).IsTrue();
        await Assert.That((await GetModelUsageAsync(ana)).ServerPaused).IsFalse();
    }

    [Test]
    public async Task With_no_ceiling_saved_only_the_budget_holds_a_household()
    {
        App.Clock.Set(new DateTimeOffset(2037, 9, 10, 12, 0, 0, TimeSpan.Zero));
        var admin = await RegisterAdminAsync();
        var ana = await App.CreateHouseholdAsync();
        await SaveAsync(admin, 50m, null);
        await AskAsync(ana, CreateUsageCosting(10m));

        var served = await AskAsync(ana, CreateInput(), CreateUsageCosting(1m));

        await Assert.That(served.IsSuccess).IsTrue();
        await Assert.That((await GetModelUsageAsync(ana)).ServerPaused).IsFalse();
    }

    [Test]
    public async Task Saving_and_clearing_the_ceiling_are_recorded_and_saving_it_again_is_not()
    {
        var admin = await RegisterAdminAsync();

        await SaveAsync(admin, 1m, 20m);
        await SaveAsync(admin, 1m, 20m);
        var saved = (await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())).Value;
        await SaveAsync(admin, 1m, null);
        await SaveAsync(admin, 1m, null);
        var cleared = (
            await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())
        ).Value;

        await Assert.That(saved.ModelCeilingUsd).IsEqualTo(20m);
        await Assert.That(cleared.ModelCeilingUsd).IsNull();
        var entries = await ListCeilingActionsAsync(admin.Id);
        await Assert.That(entries.Count).IsEqualTo(2);
        var set = entries.Single(e => e.Action == AdminActionKind.ModelCeilingSet);
        await Assert.That(set.TargetKind).IsEqualTo(AdminTargetKind.Server);
        await Assert.That(set.TargetId).IsEqualTo(Guid.Empty);
        await Assert.That(set.TargetName).IsEqualTo("Model ceiling");
        await Assert.That(set.Details).IsEqualTo("$20.00");
        await Assert
            .That(entries.Single(e => e.Action == AdminActionKind.ModelCeilingCleared).Details)
            .IsNull();
    }

    [Test]
    [Arguments("-1")]
    [Arguments("10000.01")]
    [Arguments("1.005")]
    public async Task An_amount_that_is_not_a_budget_is_refused_for_the_ceiling_and_nothing_is_saved_or_recorded(
        string amount
    )
    {
        var admin = await RegisterAdminAsync();

        var refused = await App.Send<Result>(
            new SetServerSettings(admin.Id, 2m, 512, decimal.Parse(amount))
        );

        await Assert.That(refused.Errors.Single()).IsTypeOf<BudgetInvalid>();
        var actions = (
            await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin.Id, null, 1))
        ).Value;
        await Assert.That(actions.Entries).IsEmpty();
        var settings = (
            await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())
        ).Value;
        await Assert.That(settings.ModelBudgetUsd).IsEqualTo(1m);
    }

    private static string CreateInput() => $"Mix flour {Guid.NewGuid():N}";

    private static ModelUsage CreateUsageCosting(decimal usd) =>
        new("a-model", (long)(usd * 1_000_000m), 0, new ModelPrice(1m, 0m));

    private async Task<(Guid Id, string Email)> RegisterAdminAsync()
    {
        var email = AccountScenes.CreateEmail("ana");
        return (await App.RegisterAccountAsync(email, "Ana"), email);
    }

    private Task SaveAsync((Guid Id, string Email) admin, decimal budget, decimal? ceiling) =>
        App.Send<Result>(new SetServerSettings(admin.Id, budget, null, ceiling));

    private Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, ModelUsage cost) =>
        AskAsync(caller, CreateInput(), cost);

    private async Task<Result<ModelAnswer<Proposal>>> AskAsync(
        Caller caller,
        string input,
        ModelUsage cost
    )
    {
        App.Models.Answer(ModelAsk.Mentioning(input), new Proposal("Pancakes"), cost);
        return await AskAsync(caller, input);
    }

    private async Task<Result<ModelAnswer<Proposal>>> AskAsync(Caller caller, string input) =>
        await App.UsePortAsync<ModelCaller, Result<ModelAnswer<Proposal>>>(models =>
            models.AskAsync<Proposal>(
                caller,
                ModelCapability.ExtractRecipe,
                "Read the recipe.",
                input
            )
        );

    private Task<ModelUsageSummary> GetModelUsageAsync(Caller caller) =>
        App.Send<ModelUsageSummary>(new GetModelUsage(caller));

    private async Task<IReadOnlyList<AdminActionEntry>> ListCeilingActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value.Entries.Where(e =>
                e.Action is AdminActionKind.ModelCeilingSet or AdminActionKind.ModelCeilingCleared
            )
            .ToList();
}
