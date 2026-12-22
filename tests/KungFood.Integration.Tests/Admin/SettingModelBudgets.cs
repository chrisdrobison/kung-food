using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Models;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Models;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Setting default and household model budgets.</summary>
[NotInParallel]
public class SettingModelBudgets
{
    public sealed record Proposal(string Title);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Before(Test)]
    [After(Test)]
    public async Task ForgetTheSavedDefault()
    {
        await App.ClearSavedModelBudgetAsync();
        await App.ClearSavedStorageQuotaAsync();
    }

    [Test]
    public async Task A_household_with_its_own_budget_that_has_spent_it_is_refused_with_the_budget_it_has()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetHouseholdAsync(Guid.NewGuid(), sam, 3m);
        var first = $"Mix flour {Guid.NewGuid():N}";
        var second = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(first),
            new Proposal("Pancakes"),
            CreateUsageCosting(3m)
        );

        var served = await AskAsync(sam, first);
        var refused = await AskAsync(sam, second);

        await Assert.That(served.IsSuccess).IsTrue();
        var error = refused.Errors.Single();
        await Assert.That(error).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(((ModelBudgetSpent)error).SpentUsd).IsEqualTo(3m);
        await Assert.That(((ModelBudgetSpent)error).CapUsd).IsEqualTo(3m);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(second))).IsEmpty();
    }

    [Test]
    public async Task A_budget_of_zero_is_the_budget_the_household_has_and_it_is_spent()
    {
        var sam = await App.CreateHouseholdAsync();

        await SetHouseholdAsync(Guid.NewGuid(), sam, 0m);

        var usage = await GetModelUsageAsync(sam);
        await Assert.That(usage.CapUsd).IsEqualTo(0m);
        await Assert.That(usage.BudgetSpent).IsTrue();
    }

    [Test]
    public async Task Clearing_a_household_budget_returns_it_to_the_default_and_is_recorded_with_no_details()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();
        await SetHouseholdAsync(admin.Id, sam, 3m);

        await ClearHouseholdAsync(admin.Id, sam);

        await Assert.That((await GetModelUsageAsync(sam)).CapUsd).IsEqualTo(1m);
        var cleared = (await ListAdminActionsAsync(admin.Id)).Single(e =>
            e.Action == AdminActionKind.HouseholdBudgetCleared
        );
        await Assert.That(cleared.TargetKind).IsEqualTo(AdminTargetKind.Household);
        await Assert.That(cleared.TargetId).IsEqualTo(sam.HouseholdId);
        await Assert.That(cleared.Details).IsNull();
        await Assert.That(cleared.AdminEmail).IsEqualTo(admin.Email);
    }

    [Test]
    public async Task Setting_a_household_budget_is_recorded_with_the_household_and_the_amount()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        await SetHouseholdAsync(admin.Id, sam, 3m);

        var entry = (await ListAdminActionsAsync(admin.Id)).Single();
        await Assert.That(entry.Action).IsEqualTo(AdminActionKind.HouseholdBudgetSet);
        await Assert.That(entry.TargetKind).IsEqualTo(AdminTargetKind.Household);
        await Assert.That(entry.TargetId).IsEqualTo(sam.HouseholdId);
        await Assert.That(entry.TargetName).IsNotEmpty();
        await Assert.That(entry.Details).IsEqualTo("$3.00");
    }

    [Test]
    public async Task Saving_what_a_household_already_has_or_clearing_what_it_does_not_have_succeeds_and_records_nothing()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();

        await ClearHouseholdAsync(admin.Id, sam);
        await SetHouseholdAsync(admin.Id, sam, 3m);
        await SetHouseholdAsync(admin.Id, sam, 3m);

        await Assert.That((await ListAdminActionsAsync(admin.Id)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_unknown_household_is_refused_and_nothing_is_recorded()
    {
        var admin = await RegisterAdminAsync();

        var set = await App.Send<Result>(new SetHouseholdModelBudget(admin.Id, Guid.NewGuid(), 3m));
        var cleared = await App.Send<Result>(
            new SetHouseholdModelBudget(admin.Id, Guid.NewGuid(), null)
        );

        await Assert.That(set.Errors.Single()).IsTypeOf<NoSuchHousehold>();
        await Assert.That(cleared.Errors.Single()).IsTypeOf<NoSuchHousehold>();
        await Assert.That(await ListAdminActionsAsync(admin.Id)).IsEmpty();
    }

    [Test]
    public async Task A_saved_default_is_every_budget_without_its_own_on_the_next_call_and_is_recorded()
    {
        var admin = await RegisterAdminAsync();
        var plain = await App.CreateHouseholdAsync();
        var own = await App.CreateHouseholdAsync();
        await SetHouseholdAsync(admin.Id, own, 5m);
        var before = (await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())).Value;

        await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 1024, null));

        var after = (await App.Send<Result<ServerSettingsSummary>>(new GetServerSettings())).Value;
        await Assert.That(before.ModelBudgetUsd).IsEqualTo(1m);
        await Assert.That(after.ModelBudgetUsd).IsEqualTo(2m);
        await Assert.That((await GetModelUsageAsync(plain)).CapUsd).IsEqualTo(2m);
        await Assert.That((await GetModelUsageAsync(own)).CapUsd).IsEqualTo(5m);
        var entry = (await ListAdminActionsAsync(admin.Id)).Single(e =>
            e.Action == AdminActionKind.ModelBudgetDefaultSet
        );
        await Assert.That(entry.TargetKind).IsEqualTo(AdminTargetKind.Server);
        await Assert.That(entry.TargetId).IsEqualTo(Guid.Empty);
        await Assert.That(entry.TargetName).IsEqualTo("Model budget");
        await Assert.That(entry.Details).IsEqualTo("$2.00");
    }

    [Test]
    public async Task A_saved_default_is_what_the_model_caller_holds_a_household_to()
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();
        var first = $"Mix flour {Guid.NewGuid():N}";
        var second = $"Mix flour {Guid.NewGuid():N}";
        App.Models.Answer(
            ModelAsk.Mentioning(first),
            new Proposal("Pancakes"),
            CreateUsageCosting(1.5m)
        );
        App.Models.Answer(
            ModelAsk.Mentioning(second),
            new Proposal("Waffles"),
            CreateUsageCosting(0.1m)
        );
        await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 1024, null));

        await AskAsync(sam, first);
        var underTwo = await AskAsync(sam, second);
        await App.Send<Result>(new SetServerSettings(admin.Id, 1m, 1024, null));
        var overOne = await AskAsync(sam, second);

        await Assert.That(underTwo.IsSuccess).IsTrue();
        await Assert.That(overOne.Errors.Single()).IsTypeOf<ModelBudgetSpent>();
    }

    [Test]
    public async Task Saving_the_default_already_saved_succeeds_and_records_nothing()
    {
        var admin = await RegisterAdminAsync();

        await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 1024, null));
        await App.Send<Result>(new SetServerSettings(admin.Id, 2m, 1024, null));

        await Assert.That((await ListAdminActionsAsync(admin.Id)).Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("-1")]
    [Arguments("10000.01")]
    [Arguments("1.005")]
    public async Task An_amount_that_is_not_a_budget_is_refused_for_the_default_and_for_a_household_and_nothing_is_recorded(
        string amount
    )
    {
        var admin = await RegisterAdminAsync();
        var sam = await App.CreateHouseholdAsync();
        var usd = decimal.Parse(amount);

        var asDefault = await App.Send<Result>(new SetServerSettings(admin.Id, usd, 1024, null));
        var asOwn = await App.Send<Result>(
            new SetHouseholdModelBudget(admin.Id, sam.HouseholdId, usd)
        );

        await Assert.That(asDefault.Errors.Single()).IsTypeOf<BudgetInvalid>();
        await Assert.That(asOwn.Errors.Single()).IsTypeOf<BudgetInvalid>();
        await Assert.That(await ListAdminActionsAsync(admin.Id)).IsEmpty();
        await Assert.That((await GetModelUsageAsync(sam)).CapUsd).IsEqualTo(1m);
    }

    private static ModelUsage CreateUsageCosting(decimal usd) =>
        new("a-model", (long)(usd * 1_000_000m), 0, new ModelPrice(1m, 0m));

    private async Task<(Guid Id, string Email)> RegisterAdminAsync()
    {
        var email = AccountScenes.CreateEmail("ana");
        return (await App.RegisterAccountAsync(email, "Ana"), email);
    }

    private Task SetHouseholdAsync(Guid admin, Caller household, decimal usd) =>
        App.Send<Result>(new SetHouseholdModelBudget(admin, household.HouseholdId, usd));

    private Task ClearHouseholdAsync(Guid admin, Caller household) =>
        App.Send<Result>(new SetHouseholdModelBudget(admin, household.HouseholdId, null));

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

    private async Task<IReadOnlyList<AdminActionEntry>> ListAdminActionsAsync(Guid admin) =>
        (await App.Send<Result<AdminActionPage>>(new ListAdminActions(admin, null, 1)))
            .Value.Entries.Where(e => e.Action != AdminActionKind.StorageQuotaDefaultSet)
            .ToList();
}
